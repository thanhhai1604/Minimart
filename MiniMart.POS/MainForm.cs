using System.Net.Http.Json;
using System.Text.Json;
using MiniMart.POS.Services;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace MiniMart.POS
{
    public sealed class MainForm : Form
    {
        // Phiên bản dữ liệu đã đồng bộ trên máy. Gói xác thực do máy chủ cấp có phiên bản riêng.
        private const int PhienBanDuLieuPOS = 2;
        // Hợp đồng /api/pos/auth/dongbooffline của POSAuthController.
        private const int PhienBanGoiXacThuc = 1;
        // 1. KHAI BÁO CONTROL VÀ BIẾN
        private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
        private readonly SplashPanel _splash = new() { Dock = DockStyle.Fill };
        private PosSettings _settings;
        private bool _isInitialized;
        private bool _connecting;
        private bool _settingsOpen;
        private bool _dangLuuXacThuc;
        private bool _dangChuyenNgoaiTuyen;
        private string? _cheDoPhien;
        private XacThucOfflineService.TaiKhoan? _taiKhoanPhien;
        private bool _dangXuLyMainScreen;
        private bool _dangMoMainScreenOffline;
        private Uri? _loginUri;
        private Guid? _uuidThietBi;
        private string? _deviceScriptId;
        private CancellationTokenSource? _connectionAttempt;
        private readonly CancellationTokenSource _closing = new();
        private readonly XacThucOfflineService _xacThucOffline = new();
        private readonly LocalResourceService _localResource = new();
        private static readonly HttpClient _http = new(
            new HttpClientHandler
            {
                AllowAutoRedirect = false
            })
        {
            Timeout = TimeSpan.FromSeconds(5)
        };
        // 2. KHỞI TẠO MAIN FORM
        public MainForm()
        {
            InitializeComponent();
            Text = "MiniMart POS";
            WindowState = FormWindowState.Maximized;
            ShowIcon = true;
            LoadAppIcon();
            _settings = PosSettings.Load();
            Controls.Add(_webView);
            Controls.Add(_splash);
            _webView.Visible = false;
            // Mở cài đặt máy chủ.
            _splash.SettingsRequested += (_, _) => OpenSettingsDialog();
            // Thử kết nối lại.
            _splash.RetryRequested += async (_, _) => await ConnectAsync();
            // Chủ động đăng nhập ngoại tuyến.
            _splash.OfflineRequested += async (_, _) => await ChuyenNgoaiTuyenAsync();
            // Thoát ứng dụng.
            _splash.ExitRequested += (_, _) => Close();
            // Hủy các tác vụ khi đóng ứng dụng.
            FormClosing += (_, _) => _closing.Cancel();
            // Hủy đăng ký tài nguyên Local trước khi WebView2 bị giải phóng.
            FormClosed += (_, _) => _localResource.Dispose();
            // Tự động kết nối khi khởi động POS.
            Shown += async (_, _) => await ConnectAsync();
        }
        // 3. TẢI ICON ỨNG DỤNG
        private void LoadAppIcon()
        {
            try
            {
                string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "images", "branding", "MiniMart_POS.ico");
                if (File.Exists(iconPath))
                {
                    using var stream = File.OpenRead(iconPath);
                    using var tempIcon = new Icon(stream);
                    Icon = (Icon)tempIcon.Clone();
                    return;
                }
                if (Icon.ExtractAssociatedIcon(Application.ExecutablePath) is Icon exeIcon)
                {
                    Icon = exeIcon;
                }
            }
            catch
            {
                // Giữ icon mặc định nếu không đọc được file.
            }
        }
        // 4. KHỞI TẠO WEBVIEW2
        private async Task InitializeAsync()
        {
            if (_isInitialized)
                return;
            _splash.ShowWaiting("Đang khởi tạo giao diện POS...");
            _splash.SetOfflineEnabled(false);
            // Sử dụng thư mục cố định để giữ Cache, IndexedDB và Service Worker.
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MiniMart.POS", "WebView2Data");
            Directory.CreateDirectory(userDataFolder);
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            await _webView.EnsureCoreWebView2Async(env);
            // Giữ link nội bộ cùng máy chủ trong WebView2; đẩy link ngoài (MoMo...) ra trình duyệt mặc định.
            _webView.CoreWebView2.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri))
                    return;

                if (_loginUri == null || LaCungOriginMayChu(uri))
                {
                    if (uri.Scheme is "http" or "https")
                        _webView.CoreWebView2.Navigate(uri.AbsoluteUri);
                    return;
                }

                MoTrinhDuyetNgoai(uri);
            };
            // Nhận thông điệp từ JavaScript.
            _webView.CoreWebView2.WebMessageReceived += XuLyThongDiep;
            _webView.CoreWebView2.NavigationStarting += (_, args) =>
            {
                if (_loginUri != null && Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri))
                {
                    if (!LaCungOriginMayChu(uri))
                    {
                        if (uri.Scheme is "http" or "https")
                        {
                            args.Cancel = true;
                            MoTrinhDuyetNgoai(uri);
                            return;
                        }
                        if (uri.Scheme is not ("about" or "blob" or "data"))
                        {
                            args.Cancel = true;
                            return;
                        }
                    }
                }

                if (LaTrangLogin(args.Uri))
                {
                    XoaPhienTrongBoNho();
                    if (_localResource.IsOfflineMode && new Uri(args.Uri).Query != "?mode=offline")
                    {
                        args.Cancel = true;
                        _webView.CoreWebView2.Navigate(new UriBuilder(_loginUri!) { Query = "mode=offline" }.Uri.AbsoluteUri);
                    }
                }
            };
            _isInitialized = true;
        }
        // 4.1. KIỂM TRA CÙNG ORIGIN VÀ MỞ TRÌNH DUYỆT NGOÀI
        private bool LaCungOriginMayChu(Uri uri)
        {
            return _loginUri != null &&
                (uri.Scheme is "http" or "https") &&
                uri.Scheme.Equals(_loginUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
                uri.Host.Equals(_loginUri.Host, StringComparison.OrdinalIgnoreCase) &&
                uri.Port == _loginUri.Port;
        }
        private static void MoTrinhDuyetNgoai(Uri uri)
        {
            if (uri.Scheme is not ("https" or "http"))
                return;
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[POS External] " + ex.Message);
            }
        }
        // 5. CHỦ ĐỘNG CHUYỂN SANG NGOẠI TUYẾN
        private async Task ChuyenNgoaiTuyenAsync()
        {
            if (_dangChuyenNgoaiTuyen || _settingsOpen || _closing.IsCancellationRequested)
                return;
            _dangChuyenNgoaiTuyen = true;
            _splash.SetOfflineEnabled(false);
            try
            {
                // Hủy quá trình chờ kết nối 30 giây.
                _connectionAttempt?.Cancel();
                // Chờ quá trình kết nối trước đó kết thúc.
                while (_connecting && !_closing.IsCancellationRequested)
                {
                    await Task.Delay(50);
                }
                if (_closing.IsCancellationRequested || _settingsOpen)
                    return;
                // Bỏ qua thời gian thử lại nhưng vẫn kiểm tra điều kiện Offline.
                await ConnectAsync(yeuCauNgoaiTuyen: true);
            }
            finally
            {
                _dangChuyenNgoaiTuyen = false;
                if (!_closing.IsCancellationRequested)
                {
                    _splash.SetOfflineEnabled(true);
                }
            }
        }
        // 6. KẾT NỐI MÁY CHỦ
        private async Task ConnectAsync(bool yeuCauNgoaiTuyen = false)
        {
            if (_connecting || _settingsOpen || _closing.IsCancellationRequested)
                return;
            _connecting = true;
            XoaPhienTrongBoNho();
            _loginUri = null;
            _uuidThietBi = null;
            using var attemptCancellation = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
            _connectionAttempt = attemptCancellation;
            _webView.Visible = false;
            _splash.Visible = true;
            _splash.BringToFront();
            _splash.ShowWaiting("Đang kiểm tra cấu hình POS...");
            if (yeuCauNgoaiTuyen)
            {
                _splash.SetOfflineEnabled(false);
            }
            try
            {
                // 6.1. Kiểm tra URL máy chủ
                if (string.IsNullOrWhiteSpace(_settings.PosUrl) ||
                    !PosSettings.TryNormalizeUrl(_settings.PosUrl, out var normalizedUrl))
                {
                    _splash.ShowFailure(
                        "Không thể kết nối đến máy chủ!\n" +
                        "Vui lòng kiểm tra cấu hình URL máy chủ và thử lại!");
                    return;
                }
                var loginUrl = new UriBuilder(normalizedUrl)
                {
                    Path = "/POSClient/Login",
                    Query = string.Empty,
                    Fragment = string.Empty
                }.Uri;
                bool online = false;
                // 6.2. Kết nối trực tuyến
                if (!yeuCauNgoaiTuyen)
                {
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(attemptCancellation.Token);
                    deadline.CancelAfter(TimeSpan.FromSeconds(30));
                    int attempt = 0;
                    try
                    {
                        while (!online)
                        {
                            deadline.Token.ThrowIfCancellationRequested();
                            _splash.ShowWaiting($"Đang kết nối máy chủ MiniMart... (lần {++attempt})");
                            try
                            {
                                online = await KiemTraMayChuAsync(loginUrl, deadline.Token);
                            }
                            catch (HttpRequestException)
                            {
                                // Tiếp tục thử kết nối.
                            }
                            catch (OperationCanceledException) when (!deadline.IsCancellationRequested)
                            {
                                // Request hết thời gian chờ.
                            }
                            if (!online)
                            {
                                await Task.Delay(2000, deadline.Token);
                            }
                        }
                    }
                    catch (OperationCanceledException) when (!attemptCancellation.IsCancellationRequested)
                    {
                        // Đã hết thời gian chờ 30 giây.
                    }
                }
                else
                {
                    _splash.ShowOfflineWaiting("Đang kiểm tra điều kiện đăng nhập ngoại tuyến...");
                    try
                    {
                        // Nếu máy chủ vẫn hoạt động, ưu tiên đăng nhập Online.
                        online = await KiemTraMayChuAsync(loginUrl, attemptCancellation.Token);
                    }
                    catch (HttpRequestException)
                    {
                        online = false;
                    }
                    catch (OperationCanceledException) when (!attemptCancellation.IsCancellationRequested)
                    {
                        online = false;
                    }
                }
                attemptCancellation.Token.ThrowIfCancellationRequested();
                // 6.3. Kiểm tra điều kiện ngoại tuyến
                if (!online)
                {
                    if (loginUrl.Scheme != Uri.UriSchemeHttps)
                    {
                        _splash.ShowFailure("Đăng nhập ngoại tuyến yêu cầu kết nối HTTPS!");
                        return;
                    }
                    // Native phải xác nhận máy chủ hoặc Database không khả dụng.
                    if (!await MayChuKhongKhaDung(loginUrl, attemptCancellation.Token))
                    {
                        _splash.ShowFailure(
                            "Không thể kết nối đến máy chủ hoặc kết nối không đáng tin cậy!");
                        return;
                    }
                    _splash.ShowOfflineWaiting(
                        "Mất kết nối máy chủ. Đang chuẩn bị chế độ ngoại tuyến...");
                }
                // 6.4. Khởi tạo WebView2
                using var loadDeadline = CancellationTokenSource.CreateLinkedTokenSource(attemptCancellation.Token);
                loadDeadline.CancelAfter(TimeSpan.FromSeconds(30));
                var token = loadDeadline.Token;
                await InitializeAsync();
                token.ThrowIfCancellationRequested();
                // 6.5. Lấy UUID thiết bị
                var uuid = await GetDeviceUUID(token);
                _loginUri = loginUrl;
                _uuidThietBi = uuid;
                var core = _webView.CoreWebView2;
                // 6.5.1. Cấu hình tài nguyên Local theo Origin máy chủ.
                // Tắt chế độ Local cũ trước khi kết nối lại hoặc đổi máy chủ.
                _localResource.SetOfflineMode(false);
                bool suDungLocal = false;
                if (loginUrl.Scheme == Uri.UriSchemeHttps)
                {
                    _localResource.Initialize(core, loginUrl);
                    // Nếu thiếu file, giữ cơ chế Service Worker hiện tại.
                    suDungLocal = !online && _localResource.IsReady();
                    if (!online && !suDungLocal)
                    {
                        Debug.WriteLine("Thiếu tài nguyên Offline: " +
                            string.Join(", ", _localResource.GetMissingResources()));
                    }
                }
                // Khi dùng Local, bỏ qua Service Worker để yêu cầu tải file
                // đi qua WebResourceRequested. Không xóa Cache hay IndexedDB.
                // Khi Online hoặc dùng Cache dự phòng, bật lại Service Worker.
                await core.CallDevToolsProtocolMethodAsync(
                    "Network.setBypassServiceWorker",
                    JsonSerializer.Serialize(new { bypass = suDungLocal }))
                    .WaitAsync(token);
                _localResource.SetOfflineMode(suDungLocal);
                // Xóa script UUID đã đăng ký trước đó.
                if (_deviceScriptId != null)
                {
                    core.RemoveScriptToExecuteOnDocumentCreated(_deviceScriptId);
                }
                var origin = JsonSerializer.Serialize(loginUrl.GetLeftPart(UriPartial.Authority));
                var value = JsonSerializer.Serialize(uuid?.ToString());
                // Chỉ cung cấp UUID cho trang Login thuộc máy chủ đã cấu hình.
                _deviceScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(
                    $"if (window.top === window && " +
                    $"location.origin === {origin} && " +
                    $"(location.pathname === '/POSClient/Login' || location.pathname === '/POSClient/MainScreen')) " +
                    $"Object.defineProperty(window, 'miniMartDeviceUUID', " +
                    $"{{ value: {value}, writable: false }});");
                token.ThrowIfCancellationRequested();
                // 6.6. Xác định trang đăng nhập
                Uri trangDangNhap;
                if (online)
                {
                    _splash.ShowWaiting("Đang tải màn hình đăng nhập...");
                    _splash.SetOfflineEnabled(false);
                    trangDangNhap = loginUrl;
                }
                else
                {
                    _splash.ShowOfflineWaiting("Đang tải màn hình đăng nhập ngoại tuyến...");
                    // Tải LoginOffline.html từ Local hoặc Cache Service Worker.
                    // Giữ nguyên Origin và đường dẫn Login HTTPS.
                    trangDangNhap = new UriBuilder(loginUrl)
                    {
                        Query = "mode=offline"
                    }.Uri;
                }
                // 6.7. Tải giao diện đăng nhập
                var completion = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
                {
                    completion.TrySetResult(
                        args.IsSuccess &&
                        args.HttpStatusCode >= 200 &&
                        args.HttpStatusCode < 400);
                }
                core.NavigationCompleted += OnCompleted;
                try
                {
                    core.Navigate(trangDangNhap.AbsoluteUri);
                    bool daTai = await completion.Task.WaitAsync(token);
                    if (!daTai)
                    {
                        _splash.ShowFailure(
                            "Không thể tải trang đăng nhập POS!\n" +
                            (suDungLocal
                                ? "Vui lòng kiểm tra tài nguyên trong Assets và OfflinePOS."
                                : "Vui lòng kết nối máy chủ để tải tài nguyên lần đầu."));
                        return;
                    }
                    if (!online && !LaTrangLogin(_webView.Source?.AbsoluteUri))
                    {
                        _splash.ShowFailure("Trang đăng nhập ngoại tuyến không hợp lệ!");
                        return;
                    }
                }
                finally
                {
                    core.NavigationCompleted -= OnCompleted;
                }
                // 6.8. Kiểm tra giao diện ngoại tuyến
                if (!online)
                {
                    const string script =
                        """
                        Boolean(
                            document.getElementById('posLoginForm') &&
                            window.POSIndexedDB &&
                            window.POSXacThucOffline &&
                            window.POSKetNoi &&
                            document.body.dataset.cheDo === 'OFFLINE'
                        )
                        """;
                    var ready = await core.ExecuteScriptAsync(script).WaitAsync(token);
                    if (ready != "true")
                    {
                        _splash.ShowFailure(
                            "Chưa có giao diện ngoại tuyến hợp lệ!\n" +
                            (suDungLocal
                                ? "Vui lòng kiểm tra HTML và JavaScript đã đóng gói."
                                : "Vui lòng kết nối máy chủ và thử lại."));
                        return;
                    }
                    if (uuid == null)
                    {
                        _splash.ShowFailure("Không thể xác định UUID thiết bị POS!");
                        return;
                    }
                }
                // 6.9. Hiển thị màn hình đăng nhập
                token.ThrowIfCancellationRequested();
                _splash.Visible = false;
                _webView.Visible = true;
                _webView.BringToFront();
            }
            catch (OperationCanceledException)
            {
                if (!_closing.IsCancellationRequested && !attemptCancellation.IsCancellationRequested)
                {
                    _splash.ShowFailure(
                        "Không thể kết nối đến máy chủ!\n" +
                        "Vui lòng kiểm tra cấu hình URL máy chủ và thử lại!");
                }
            }
            catch (Exception ex)
            {
                if (!_closing.IsCancellationRequested && !attemptCancellation.IsCancellationRequested)
                {
                    Debug.WriteLine("[POS] " + ex.Message);
                    _splash.ShowFailure("Không thể khởi động POS. Vui lòng kiểm tra kết nối và các tệp cài đặt.");
                }
            }
            finally
            {
                _connectionAttempt = null;
                _connecting = false;
            }
        }
        // 7. KIỂM TRA MÁY CHỦ VÀ CƠ SỞ DỮ LIỆU
        private static async Task<bool> KiemTraMayChuAsync(Uri loginUri, CancellationToken token)
        {
            // Kiểm tra API trạng thái máy chủ và Database.
            using var response = await _http.GetAsync(
                new Uri(loginUri, "/api/pos/dongbo/trangthai"), token);
            if (!response.IsSuccessStatusCode)
                return false;
            using var json = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(token));
            bool mayChuSanSang =
                json.RootElement.TryGetProperty("thanhCong", out var thanhCong) &&
                thanhCong.ValueKind == JsonValueKind.True;
            if (!mayChuSanSang)
                return false;
            // Kiểm tra trang đăng nhập có thể tải được.
            using var loginResponse = await _http.GetAsync(
                loginUri, HttpCompletionOption.ResponseHeadersRead, token);
            return loginResponse.IsSuccessStatusCode;
        }
        // 8. KIỂM TRA NGUỒN THÔNG ĐIỆP
        private bool LaTrangLogin(string? diaChi)
        {
            // Chỉ nhận thông điệp từ trang Login HTTPS thuộc máy chủ đã cấu hình.
            return _loginUri is { Scheme: "https" } &&
                Uri.TryCreate(diaChi, UriKind.Absolute, out var uri) &&
                uri.Scheme == _loginUri.Scheme &&
                uri.Host == _loginUri.Host &&
                uri.Port == _loginUri.Port &&
                uri.AbsolutePath == _loginUri.AbsolutePath;
        }
        // 9. XỬ LÝ THÔNG ĐIỆP TỪ JAVASCRIPT
        private async void XuLyThongDiep(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (LaTrangMainScreen(e.Source) && LaTrangMainScreen(_webView.Source?.AbsoluteUri))
            {
                await XuLyMainScreenAsync(e.WebMessageAsJson);
                return;
            }
            if (!LaTrangLogin(e.Source) ||
                !LaTrangLogin(_webView.Source?.AbsoluteUri) ||
                _closing.IsCancellationRequested)
            {
                return;
            }
            string? maYeuCau = null;
            string loaiPhanHoi = "KET_QUA_LUU_XAC_THUC_ONLINE";
            bool daNhanKhoa = false;
            var loginUri = _loginUri!;
            try
            {
                using var json = JsonDocument.Parse(e.WebMessageAsJson);
                var goc = json.RootElement;
                if (goc.ValueKind != JsonValueKind.Object ||
                    !goc.TryGetProperty("loai", out var loai) ||
                    loai.ValueKind != JsonValueKind.String)
                {
                    return;
                }
                var lenh = loai.GetString();
                // 9.1. Mở cài đặt máy chủ
                if (lenh == "MO_CAI_DAT_MAY_CHU")
                {
                    if (!_dangLuuXacThuc && !_connecting && !_settingsOpen)
                    {
                        OpenSettingsDialog(tuTrangDangNhap: true);
                    }
                    return;
                }
                // 9.1.1. Chuyển từ Login Offline sang Login Online.
                if (lenh == "CHUYEN_TRUC_TUYEN")
                {
                    loaiPhanHoi = "KET_QUA_CHUYEN_TRUC_TUYEN";
                    maYeuCau = goc.GetProperty("maYeuCau").GetString();
                    if (!Guid.TryParse(maYeuCau, out _) ||
                        new Uri(e.Source).Query != "?mode=offline")
                        return;
                    if (_dangLuuXacThuc || _connecting || _settingsOpen)
                        throw new InvalidOperationException();
                    _dangLuuXacThuc = true;
                    daNhanKhoa = true;
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    if (!await KiemTraMayChuAsync(loginUri, timeout.Token))
                    {
                        TraKetQuaXacThuc(loginUri, maYeuCau, false,
                            "Máy chủ chưa sẵn sàng. Vui lòng thử lại!", loaiPhanHoi);
                        return;
                    }
                    if (_loginUri != loginUri || !LaTrangLogin(_webView.Source?.AbsoluteUri))
                        return;
                    TraKetQuaXacThuc(loginUri, maYeuCau, true,
                        "Đang kết nối trực tuyến.", loaiPhanHoi);
                    // ConnectAsync tự cấu hình lại Local Resource và Service Worker.
                    await ConnectAsync();
                    return;
                }
                // 9.1.2. Tương thích với yêu cầu mở MainScreen từ LoginOffline.html.
                if (lenh == "MO_MAINSCREEN_OFFLINE")
                {
                    if (new Uri(e.Source).Query == "?mode=offline")
                        await MoMainScreenOfflineAsync(loginUri);
                    return;
                }
                // 9.2. Kiểm tra loại yêu cầu
                if (lenh != "LUU_XAC_THUC_ONLINE" && lenh != "DANG_NHAP_OFFLINE" &&
                    lenh != "XOA_XAC_THUC_POS_CU")
                    return;
                if (_uuidThietBi is not Guid uuid)
                    return;
                if (lenh == "DANG_NHAP_OFFLINE")
                {
                    loaiPhanHoi = "KET_QUA_DANG_NHAP_OFFLINE";
                }
                if (lenh == "XOA_XAC_THUC_POS_CU")
                    loaiPhanHoi = "KET_QUA_XOA_XAC_THUC_POS_CU";
                maYeuCau = goc.GetProperty("maYeuCau").GetString();
                if (!Guid.TryParse(maYeuCau, out _))
                    return;
                // Ngăn nhiều yêu cầu xác thực đồng thời.
                if (_dangLuuXacThuc || _settingsOpen || _connecting)
                    throw new InvalidOperationException();
                _dangLuuXacThuc = true;
                daNhanKhoa = true;
                // 9.2.1. Đọc thông tin tài khoản xác nhận
                var tenDN = goc.TryGetProperty("tenDN", out var dn) && dn.ValueKind == JsonValueKind.String ? dn.GetString() ?? "" : "";
                var matKhau = goc.TryGetProperty("matKhau", out var mk) && mk.ValueKind == JsonValueKind.String ? mk.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(tenDN) || string.IsNullOrEmpty(matKhau) || tenDN.Length > 256 || matKhau.Length > 1024)
                {
                    TraKetQuaXacThuc(loginUri, maYeuCau, false, "Vui lòng nhập tên đăng nhập và mật khẩu hợp lệ!", loaiPhanHoi, maLoi: "THONGTINXACTHUCKHONGHOPLE");
                    return;
                }
                // 9.2.2. Xác thực quyền xóa POS cũ
                if (lenh == "XOA_XAC_THUC_POS_CU")
                {
                    var (thanhCong, maLoi, thongBao) = await XoaXacThucPOSCuAsync(loginUri, uuid, tenDN, matKhau);
                    TraKetQuaXacThuc(loginUri, maYeuCau, thanhCong, thongBao, loaiPhanHoi, maLoi: maLoi);
                    return;
                }
                // 9.3. Xác thực ngoại tuyến
                if (lenh == "DANG_NHAP_OFFLINE")
                {
                    XoaPhienTrongBoNho();
                    var kqOffline = await DangNhapOffline(loginUri, uuid, tenDN, matKhau);
                    bool phienHopLe = kqOffline.ThanhCong && kqOffline.TaiKhoan != null &&
                        _loginUri == loginUri && _uuidThietBi == uuid &&
                        LaTrangLogin(_webView.Source?.AbsoluteUri);
                    if (phienHopLe)
                    {
                        _taiKhoanPhien = kqOffline.TaiKhoan;
                        _cheDoPhien = "OFFLINE";
                    }
                    // Giải phóng khóa trước khi thông báo kết quả cho JavaScript.
                    _dangLuuXacThuc = false;
                    daNhanKhoa = false;
                    TraKetQuaXacThuc(loginUri, maYeuCau, phienHopLe,
                        phienHopLe || !kqOffline.ThanhCong ? kqOffline.ThongBao : "Phiên đăng nhập không còn hợp lệ!",
                        loaiPhanHoi, phienHopLe ? kqOffline.TaiKhoan : null);
                    // Native chủ động điều hướng, không phụ thuộc lệnh thứ hai từ JavaScript.
                    if (phienHopLe)
                        await MoMainScreenOfflineAsync(loginUri);
                    return;
                }
                XoaPhienTrongBoNho();
                // 9.4. Xác thực trực tuyến
                // Native tự xác thực với API, không tin kết quả do JavaScript gửi.
                // Sử dụng Cookie riêng để không thay đổi Session của WebView2.
                using var http = new HttpClient(
                    new HttpClientHandler
                    {
                        AllowAutoRedirect = false,
                        UseCookies = true
                    })
                {
                    Timeout = TimeSpan.FromSeconds(20)
                };
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    new Uri(loginUri, "/api/pos/auth/login"));
                req.Headers.Add("X-POS-UUID", uuid.ToString());
                req.Content = JsonContent.Create(new
                {
                    tenDN,
                    matKhau
                });
                using var response = await http.SendAsync(req, _closing.Token);
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException();
                using var ketQua = JsonDocument.Parse(
                    await response.Content.ReadAsStringAsync(_closing.Token));
                var kq = ketQua.RootElement;
                if (!kq.GetProperty("success").GetBoolean())
                    throw new InvalidOperationException();
                var nv = kq.GetProperty("user");
                var pos = kq.GetProperty("posList");
                if (pos.GetArrayLength() != 1)
                    throw new InvalidOperationException();
                var may = pos[0];
                static string Lay(JsonElement obj, string key)
                {
                    return obj.GetProperty(key).GetString() ?? "";
                }
                var maST = Lay(may, "maST");
                var maPOS = Lay(may, "maPOS");
                if (maST != Lay(nv, "maST") ||
                    may.GetProperty("trangThaiSuDung").GetInt32() != 1 ||
                    string.IsNullOrWhiteSpace(maST) ||
                    string.IsNullOrWhiteSpace(maPOS))
                {
                    throw new InvalidOperationException();
                }
                var quyen = nv.GetProperty("permissions")
                    .EnumerateArray()
                    .Select(x => x.GetString() ?? "")
                    .ToArray();
                var taiKhoan = new XacThucOfflineService.TaiKhoan(
                    Lay(nv, "maNV"),
                    Lay(nv, "tenDN"),
                    Lay(nv, "hoTen"),
                    maST,
                    maPOS,
                    uuid,
                    quyen);
                if (!taiKhoan.Quyen.Contains("POS"))
                    throw new InvalidOperationException();
                // 9.5. Đồng bộ dữ liệu xác thực Offline
                // Sử dụng cùng HttpClient để giữ Session POS.
                using var reqOffline = new HttpRequestMessage(
                    HttpMethod.Post,
                    new Uri(loginUri, "/api/pos/auth/dongbooffline"));
                reqOffline.Headers.Add("X-POS-UUID", uuid.ToString());
                reqOffline.Content = JsonContent.Create(new
                {
                    tenDN,
                    matKhau,
                    maST,
                    maPOS
                });
                using var responseOffline = await http.SendAsync(reqOffline, _closing.Token);
                responseOffline.EnsureSuccessStatusCode();
                using var jsonOffline = JsonDocument.Parse(
                    await responseOffline.Content.ReadAsStringAsync(_closing.Token));
                var duLieu = jsonOffline.RootElement;
                // Kiểm tra kết quả và phạm vi đồng bộ.
                if (!duLieu.GetProperty("thanhCong").GetBoolean() ||
                    duLieu.GetProperty("uuid").GetGuid() != uuid ||
                    Lay(duLieu, "maST") != maST ||
                    Lay(duLieu, "maPOS") != maPOS ||
                    duLieu.GetProperty("phienBanCauTruc").GetInt32() != PhienBanGoiXacThuc)
                {
                    throw new InvalidOperationException();
                }
                // Lấy thời gian xác thực từ máy chủ.
                var thoiGian = duLieu.GetProperty("thoiGianMayChu").GetDateTimeOffset();
                var thoiGianHetHan = duLieu.GetProperty("thoiGianHetHan").GetDateTimeOffset();
                if (thoiGianHetHan <= thoiGian ||
                    thoiGianHetHan > thoiGian.AddHours(24))
                {
                    throw new InvalidOperationException();
                }
                // Lấy danh sách tài khoản được phép sử dụng POS.
                List<XacThucOfflineService.TaiKhoan> danhSachTaiKhoan =
                [
                 .. duLieu.GetProperty("danhSachTaiKhoan")
                    .EnumerateArray()
                    .Select(x => new XacThucOfflineService.TaiKhoan(
                        Lay(x, "maNV"),
                        Lay(x, "tenDN"),
                        Lay(x, "hoTen"),
                        Lay(x, "maST"),
                        maPOS,
                        uuid,
                        [
                            .. x.GetProperty("permissions")
                                .EnumerateArray()
                                .Select(q => q.GetString() ?? "")
                        ]))
                ];
                // Kiểm tra số lượng tài khoản.
                if (danhSachTaiKhoan.Count != duLieu.GetProperty("soLuongTaiKhoan").GetInt32())
                {
                    throw new InvalidOperationException();
                }
                // Lấy dữ liệu kiểm chứng mật khẩu.
                var xacThuc = duLieu.GetProperty("xacThuc");
                if (Lay(xacThuc, "maNV") != taiKhoan.MaNV ||
                    Lay(xacThuc, "tenDN") != taiKhoan.TenDN)
                {
                    throw new InvalidOperationException();
                }
                var duLieuKiemChung = Lay(xacThuc, "duLieuKiemChung");
                if (string.IsNullOrWhiteSpace(duLieuKiemChung))
                    throw new InvalidOperationException();
                // Lấy thông tin mới nhất của tài khoản đang đăng nhập.
                var taiKhoanMoi = danhSachTaiKhoan.SingleOrDefault(
                    x => x.MaNV == taiKhoan.MaNV &&
                         x.TenDN == taiKhoan.TenDN);
                if (taiKhoanMoi == null || !taiKhoanMoi.Quyen.Contains("POS"))
                    throw new InvalidOperationException();
                // Kiểm tra trang đăng nhập và thiết bị vẫn hợp lệ.
                if (_loginUri != loginUri ||
                    _uuidThietBi != uuid ||
                    !LaTrangLogin(_webView.Source?.AbsoluteUri))
                {
                    return;
                }
                // 9.6. Lưu dữ liệu xác thực bằng DPAPI
                await Task.Run(() =>
                {
                    // Cập nhật phân quyền và thu hồi tài khoản không còn hợp lệ.
                    _xacThucOffline.CapNhatDanhSachTaiKhoan(
                        danhSachTaiKhoan, uuid, maST, maPOS);
                    // Lưu dữ liệu kiểm chứng mật khẩu.
                    _xacThucOffline.LuuDuLieuKiemChung(
                        taiKhoanMoi,
                        duLieuKiemChung,
                        thoiGian,
                        thoiGianHetHan);
                }, _closing.Token);
                // Chỉ thiết lập phiên sau khi xác thực native và đồng bộ thành công.
                if (_loginUri != loginUri || _uuidThietBi != uuid || !LaTrangLogin(_webView.Source?.AbsoluteUri))
                    return;
                _taiKhoanPhien = taiKhoanMoi;
                _cheDoPhien = "ONLINE";
                // Không trả Password Hash về JavaScript.
                TraKetQuaXacThuc(
                    loginUri,
                    maYeuCau,
                    true,
                    "Đã đồng bộ dữ liệu xác thực ngoại tuyến.");
            }
            catch (Exception)
            {
                if (maYeuCau != null)
                {
                    TraKetQuaXacThuc(
                        loginUri,
                        maYeuCau,
                        false,
                        "Không thể xử lý xác thực. Vui lòng thử lại!",
                        loaiPhanHoi);
                }
            }
            finally
            {
                if (daNhanKhoa)
                {
                    _dangLuuXacThuc = false;
                }
            }
        }
        // 9.6.1. MỞ MAINSCREEN OFFLINE SAU KHI XÁC THỰC
        private async Task MoMainScreenOfflineAsync(Uri loginUri)
        {
            if (_dangMoMainScreenOffline || _closing.IsCancellationRequested)
                return;
            _dangMoMainScreenOffline = true;
            try
            {
                var taiKhoan = _taiKhoanPhien;
                if (_cheDoPhien != "OFFLINE" || taiKhoan == null ||
                    _uuidThietBi != taiKhoan.UUID || !taiKhoan.Quyen.Contains("POS") ||
                    _loginUri != loginUri || _connecting || _settingsOpen ||
                    !LaTrangLogin(_webView.Source?.AbsoluteUri))
                    throw new InvalidOperationException("Phiên đăng nhập ngoại tuyến không hợp lệ!");
                if (!_localResource.IsReady())
                    throw new InvalidOperationException("Thiếu tài nguyên ngoại tuyến:\n" +
                        string.Join("\n", _localResource.GetMissingResources()));
                var core = _webView.CoreWebView2;
                _localResource.SetOfflineMode(true);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                await core.CallDevToolsProtocolMethodAsync("Network.setBypassServiceWorker",
                    "{\"bypass\":true}").WaitAsync(timeout.Token);
                if (_taiKhoanPhien != taiKhoan || _loginUri != loginUri ||
                    !LaTrangLogin(_webView.Source?.AbsoluteUri))
                    throw new InvalidOperationException("Phiên POS đã thay đổi!");
                var uri = new UriBuilder(loginUri)
                {
                    Path = "/POSClient/MainScreen",
                    Query = "mode=offline",
                    Fragment = string.Empty
                }.Uri;
                var completion = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                ulong? navigationId = null;
                void OnStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
                {
                    if (args.Uri == uri.AbsoluteUri)
                        navigationId = args.NavigationId;
                }
                void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
                {
                    if (navigationId == args.NavigationId)
                        completion.TrySetResult(args);
                }
                core.NavigationStarting += OnStarting;
                core.NavigationCompleted += OnCompleted;
                try
                {
                    Debug.WriteLine("[POS Offline] Navigate: " + uri.AbsoluteUri);
                    core.Navigate(uri.AbsoluteUri);
                    var result = await completion.Task.WaitAsync(timeout.Token);
                    if (!result.IsSuccess || result.HttpStatusCode != 200 ||
                        !LaTrangMainScreen(core.Source))
                        throw new InvalidOperationException($"MainScreen: HTTP {result.HttpStatusCode}, {result.WebErrorStatus}");
                    Debug.WriteLine("[POS Offline] MainScreen đã tải thành công.");
                }
                finally
                {
                    core.NavigationStarting -= OnStarting;
                    core.NavigationCompleted -= OnCompleted;
                }
            }
            catch (Exception ex) when (!_closing.IsCancellationRequested)
            {
                Debug.WriteLine("[POS Offline] " + ex.Message);
                XoaPhienTrongBoNho();
                MessageBox.Show(this, "Không thể mở màn hình chính ngoại tuyến. Vui lòng kiểm tra các tệp cài đặt POS.",
                    "MiniMart POS", MessageBoxButtons.OK, MessageBoxIcon.Error);
                await ConnectAsync(yeuCauNgoaiTuyen: true);
            }
            catch (OperationCanceledException) when (_closing.IsCancellationRequested)
            {
                // Ứng dụng đang đóng.
            }
            finally
            {
                _dangMoMainScreenOffline = false;
            }
        }
        // 9.7. XÓA XÁC THỰC POS CŨ
        // API kiểm tra phải được triển khai trước khi bật nút xóa trên giao diện.
        // Không có API hoặc không xác minh được thì tuyệt đối không xóa.
        private async Task<(bool ThanhCong, string MaLoi, string ThongBao)> XoaXacThucPOSCuAsync(Uri loginUri, Guid uuid, string tenDN, string matKhau)
        {
            const string script = """
                (async () => {
                    if (!window.POSIndexedDB || await window.POSIndexedDB.coGiaoDichCho())
                        return null;
                    return await window.POSIndexedDB.layThongTinDongBo();
                })()
                """;
            var raw = await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                "Runtime.evaluate", JsonSerializer.Serialize(new
                {
                    expression = script,
                    awaitPromise = true,
                    returnByValue = true
                }));
            using var json = JsonDocument.Parse(raw);
            if (json.RootElement.TryGetProperty("exceptionDetails", out _) ||
                !json.RootElement.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("value", out var meta) ||
                meta.ValueKind != JsonValueKind.Object ||
                !Guid.TryParse(meta.GetProperty("UUID").GetString(), out var uuidCu) ||
                uuidCu != uuid)
                throw new InvalidOperationException();
            var maST = meta.GetProperty("MaST").GetString() ?? "";
            var maPOS = meta.GetProperty("MaPOS").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(maST) || string.IsNullOrWhiteSpace(maPOS))
                throw new InvalidOperationException();
            // Dùng session đăng nhập hiện tại của WebView2, không tin quyền do JS gửi.
            var api = new Uri(loginUri, "/api/pos/dongbo/kiemtraxoacucbo");
            var cookies = await _webView.CoreWebView2.CookieManager.GetCookiesAsync(api.AbsoluteUri);
            using var http = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            })
            { Timeout = TimeSpan.FromSeconds(15) };
            using var req = new HttpRequestMessage(HttpMethod.Post, api);
            req.Headers.Add("X-POS-UUID", uuid.ToString());
            req.Headers.TryAddWithoutValidation("Cookie", string.Join("; ",
                cookies.Select(c => $"{c.Name}={c.Value}")));
            req.Content = JsonContent.Create(new { maSTCu = maST, maPOSCu = maPOS, uuidCu, tenDN = tenDN.Trim(), matKhau });
            using var response = await http.SendAsync(req, _closing.Token);
            using var kq = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_closing.Token));
            var goc = kq.RootElement;
            if (!response.IsSuccessStatusCode ||
                !goc.TryGetProperty("thanhCong", out var thanhCong) || thanhCong.ValueKind != JsonValueKind.True ||
                !goc.TryGetProperty("choPhepXoa", out var choPhep) || choPhep.ValueKind != JsonValueKind.True)
            {
                var maLoi = goc.TryGetProperty("maLoi", out var ma) && ma.ValueKind == JsonValueKind.String ? ma.GetString() ?? "LOIXACTHUC" : "LOIXACTHUC";
                var thongBao = goc.TryGetProperty("thongBao", out var tb) && tb.ValueKind == JsonValueKind.String ? tb.GetString() ?? "Không thể xác thực quyền xóa!" : "Không thể xác thực quyền xóa!";
                return (false, maLoi, thongBao);
            }
            // Kiểm tra lại Metadata và giao dịch chờ trước khi xóa.
            var rawMoi = await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                "Runtime.evaluate", JsonSerializer.Serialize(new { expression = script, awaitPromise = true, returnByValue = true }));
            using var jsonMoi = JsonDocument.Parse(rawMoi);
            if (jsonMoi.RootElement.TryGetProperty("exceptionDetails", out _) ||
                !jsonMoi.RootElement.TryGetProperty("result", out var resultMoi) ||
                !resultMoi.TryGetProperty("value", out var metaMoi) || metaMoi.ValueKind != JsonValueKind.Object ||
                !Guid.TryParse(metaMoi.GetProperty("UUID").GetString(), out var uuidMoi) || uuidMoi != uuidCu ||
                metaMoi.GetProperty("MaST").GetString() != maST || metaMoi.GetProperty("MaPOS").GetString() != maPOS)
                return (false, "DULIEUCUCBOTHAYDOI", "Dữ liệu cục bộ đã thay đổi hoặc có giao dịch chưa đồng bộ!");
            if (_loginUri != loginUri || _uuidThietBi != uuid || !LaTrangLogin(_webView.Source?.AbsoluteUri) || _closing.IsCancellationRequested)
                return (false, "PHIENKHONGHOPLE", "Phiên đăng nhập không còn hợp lệ!");
            // Chỉ xóa xác thực đúng phạm vi cũ. IndexedDB vẫn giữ nguyên ở bước này.
            await Task.Run(() => _xacThucOffline.XoaTheoPOS(uuidCu, maST, maPOS), _closing.Token);
            return (true, "OK", "Đã xóa xác thực ngoại tuyến của POS cũ.");
        }
        // 10. XÁC NHẬN MÁY CHỦ KHÔNG KHẢ DỤNG
        private async Task<bool> MayChuKhongKhaDung(
            Uri loginUri,
            CancellationToken cancellationToken = default)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                _closing.Token, cancellationToken);
            try
            {
                using var response = await _http.GetAsync(
                    new Uri(loginUri, "/api/pos/dongbo/trangthai"),
                    linked.Token);
                // Chỉ chấp nhận HTTP 503 khi API xác nhận mất kết nối Database.
                if ((int)response.StatusCode != 503)
                    return false;
                using var json = JsonDocument.Parse(
                    await response.Content.ReadAsStringAsync(linked.Token));
                return json.RootElement.TryGetProperty("maLoi", out var ma) &&
                    ma.GetString() == "MATKETNOIDB";
            }
            catch (HttpRequestException ex) when (
                ex.HttpRequestError is HttpRequestError.ConnectionError or
                HttpRequestError.NameResolutionError)
            {
                // Không thể kết nối hoặc phân giải máy chủ.
                return true;
            }
            catch (OperationCanceledException) when (!linked.IsCancellationRequested)
            {
                // Máy chủ không phản hồi trong thời hạn.
                return true;
            }
            // Các lỗi khác, bao gồm lỗi chứng chỉ HTTPS,
            // không được xem là điều kiện đăng nhập ngoại tuyến.
        }
        // 11. ĐĂNG NHẬP NGOẠI TUYẾN
        private async Task<XacThucOfflineService.KetQua> DangNhapOffline(
            Uri loginUri,
            Guid uuid,
            string tenDN,
            string matKhau)
        {
            // 11.1. Kiểm tra kết nối máy chủ
            if (!await MayChuKhongKhaDung(loginUri))
            {
                return new(
                    false,
                    "Máy chủ đang khả dụng hoặc kết nối không đáng tin cậy. " +
                    "Vui lòng đăng nhập trực tuyến!");
            }
            if (_loginUri != loginUri ||
                _uuidThietBi != uuid ||
                !LaTrangLogin(_webView.Source?.AbsoluteUri))
            {
                return new(false, "Trang đăng nhập không còn hợp lệ!");
            }
            // 11.2. Đọc Metadata từ IndexedDB
            // Metadata chỉ dùng để đối chiếu.
            // Quyền và mật khẩu lấy từ bản ghi DPAPI.
            const string script =
                """
                window.POSIndexedDB
                    ? window.POSIndexedDB.layThongTinDongBo()
                    : null
                """;
            // Sử dụng DevTools Protocol để đọc kết quả bất đồng bộ từ IndexedDB.
            var thamSo = JsonSerializer.Serialize(new
            {
                expression = script,
                awaitPromise = true,
                returnByValue = true
            });
            var raw = await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                "Runtime.evaluate", thamSo);
            using var json = JsonDocument.Parse(raw);
            // 11.3. Kiểm tra dữ liệu đồng bộ
            if (json.RootElement.TryGetProperty("exceptionDetails", out _) ||
                !json.RootElement.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("value", out var meta) ||
                meta.ValueKind != JsonValueKind.Object ||
                !meta.TryGetProperty("UUID", out var id) ||
                !Guid.TryParse(id.GetString(), out var uuidMeta) ||
                uuidMeta != uuid ||
                !meta.TryGetProperty("PhienBanCauTruc", out var version) ||
                !version.TryGetInt32(out var v) ||
                v != PhienBanDuLieuPOS ||
                !meta.TryGetProperty("NgayDongBo", out var ngay) ||
                string.IsNullOrWhiteSpace(ngay.GetString()) ||
                !meta.TryGetProperty("MaST", out var st) ||
                !meta.TryGetProperty("MaPOS", out var pos))
            {
                return new(false, "POS chưa có dữ liệu đồng bộ hợp lệ!");
            }
            var maST = st.GetString() ?? "";
            var maPOS = pos.GetString() ?? "";
            if (string.IsNullOrWhiteSpace(maST) ||
                string.IsNullOrWhiteSpace(maPOS))
            {
                return new(
                    false,
                    "Thông tin siêu thị hoặc thiết bị POS không hợp lệ!");
            }
            // Kiểm tra lại trang sau khi đọc IndexedDB.
            if (_loginUri != loginUri ||
                _uuidThietBi != uuid ||
                !LaTrangLogin(_webView.Source?.AbsoluteUri))
            {
                return new(false, "Trang đăng nhập không còn hợp lệ!");
            }
            // 11.4. Xác thực bằng DPAPI
            return await Task.Run(
                () => _xacThucOffline.XacThuc(
                    tenDN, matKhau, uuid, maST, maPOS),
                _closing.Token);
        }
        // 12. TRẢ KẾT QUẢ XÁC THỰC CHO JAVASCRIPT
        private void TraKetQuaXacThuc(
            Uri loginUri,
            string maYeuCau,
            bool thanhCong,
            string thongBao,
            string loai = "KET_QUA_LUU_XAC_THUC_ONLINE",
            XacThucOfflineService.TaiKhoan? taiKhoan = null,
            string? maLoi = null)
        {
            if (_closing.IsCancellationRequested ||
                _loginUri != loginUri ||
                !LaTrangLogin(_webView.Source?.AbsoluteUri))
            {
                return;
            }
            // Chỉ trả thông tin tài khoản và phân quyền.
            // Không trả mật khẩu hoặc Password Hash.
            var ketQua = new
            {
                loai,
                maYeuCau,
                thanhCong,
                maLoi = maLoi ?? (thanhCong ? "OK" : "LOIXACTHUC"),
                thongBao,
                taiKhoan = thanhCong && taiKhoan != null
                    ? new
                    {
                        maNV = taiKhoan.MaNV,
                        tenDN = taiKhoan.TenDN,
                        hoTen = taiKhoan.HoTen,
                        maST = taiKhoan.MaST,
                        maPOS = taiKhoan.MaPOS,
                        uuid = taiKhoan.UUID,
                        permissions = taiKhoan.Quyen
                    }
                    : null
            };
            _webView.CoreWebView2.PostWebMessageAsJson(
                JsonSerializer.Serialize(ketQua));
        }
        // 13. MỞ CÀI ĐẶT MÁY CHỦ
        private async void OpenSettingsDialog(bool tuTrangDangNhap = false)
        {
            if (_settingsOpen ||
                _dangLuuXacThuc ||
                _dangChuyenNgoaiTuyen ||
                _closing.IsCancellationRequested)
            {
                return;
            }
            // Chỉ cho phép mở từ Splash hoặc trang Login hợp lệ.
            if (tuTrangDangNhap)
            {
                if (!_webView.Visible ||
                    !LaTrangLogin(_webView.Source?.AbsoluteUri))
                {
                    return;
                }
            }
            else if (!_splash.Visible)
            {
                return;
            }
            _settingsOpen = true;
            bool wasConnecting = _connecting;
            bool saved = false;
            try
            {
                // Dừng quá trình kết nối trước khi mở cài đặt.
                _connectionAttempt?.Cancel();
                while (_connecting && !_closing.IsCancellationRequested)
                {
                    await Task.Delay(50);
                }
                if (_closing.IsCancellationRequested)
                    return;
                // Mở SettingsForm hiện tại.
                using var dlg = new SettingsForm(_settings);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _settings = dlg.SavedSettings;
                    saved = true;
                }
            }
            finally
            {
                _settingsOpen = false;
            }
            // Kết nối lại nếu lưu cấu hình mới.
            if ((saved || wasConnecting) && !_closing.IsCancellationRequested)
            {
                await ConnectAsync();
            }
            // Nếu chọn Cancel, giữ nguyên màn hình đăng nhập hiện tại.
        }
        // 14. LẤY UUID THIẾT BỊ
        private static async Task<Guid?> GetDeviceUUID(CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            var stopwatch = Stopwatch.StartNew();
            Debug.WriteLine("[POS UUID] Bắt đầu lấy UUID (timeout 8 giây).");
            try
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = Path.Combine(
                            Environment.SystemDirectory,
                            "WindowsPowerShell",
                            "v1.0",
                            "powershell.exe"),
                        Arguments =
                            "-NoProfile -NonInteractive " +
                            "-Command \"(Get-CimInstance Win32_ComputerSystemProduct).UUID\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true
                    }
                };
                Debug.WriteLine($"[POS UUID] PowerShell: {process.StartInfo.FileName}");
                if (!process.Start())
                {
                    Debug.WriteLine("[POS UUID] Không khởi động được PowerShell.");
                    return null;
                }
                try
                {
                    var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
                    await process.WaitForExitAsync(timeout.Token);
                    Debug.WriteLine($"[POS UUID] ExitCode: {process.ExitCode}");
                    Debug.WriteLine($"[POS UUID] Output: {output.Trim()}");
                    return process.ExitCode == 0 &&
                        Guid.TryParse(output.Trim(), out var id) &&
                        id != Guid.Empty &&
                        id != Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff")
                        ? id
                        : null;
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        process.Kill(true);
                    }
                }
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                Debug.WriteLine($"[POS UUID] Exception: {ex.GetType().Name}");
                Debug.WriteLine($"[POS UUID] Message: {ex.Message}");
                Debug.WriteLine($"[POS UUID] StackTrace: {ex.StackTrace}");
                Debug.WriteLine($"[POS UUID] Timeout: {timeout.IsCancellationRequested}");
                return null;
            }
            finally
            {
                Debug.WriteLine($"[POS UUID] TotalSeconds: {stopwatch.Elapsed.TotalSeconds:F3}");
            }
        }
        // 15. KHỞI TẠO FORM COMPONENT
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new(typeof(MainForm));
            SuspendLayout();
            ClientSize = new Size(274, 229);
            if (resources.GetObject("$this.Icon") is Icon formIcon)
            {
                Icon = formIcon;
            }
            Name = "MainForm";
            Load += MainForm_Load;
            ResumeLayout(false);
        }
        private void MainForm_Load(object? sender, EventArgs e)
        {
            LoadAppIcon();
        }
        // 16. QUẢN LÝ PHIÊN ĐĂNG NHẬP POS
        private void XoaPhienTrongBoNho()
        {
            _cheDoPhien = null;
            _taiKhoanPhien = null;
        }
        private bool LaTrangMainScreen(string? diaChi)
        {
            return _loginUri is { Scheme: "https" } &&
                Uri.TryCreate(diaChi, UriKind.Absolute, out var uri) &&
                uri.Scheme == _loginUri.Scheme && uri.Host == _loginUri.Host &&
                uri.Port == _loginUri.Port && uri.AbsolutePath == "/POSClient/MainScreen";
        }
        // 17. XỬ LÝ THÔNG ĐIỆP MAINSCREEN
        private async Task XuLyMainScreenAsync(string message)
        {
            if (_closing.IsCancellationRequested || _dangXuLyMainScreen)
                return;
            string? maYeuCau = null;
            string? loaiPhanHoi = null;
            _dangXuLyMainScreen = true;
            try
            {
                using var json = JsonDocument.Parse(message);
                var goc = json.RootElement;
                var lenh = goc.GetProperty("loai").GetString();
                loaiPhanHoi = lenh switch
                {
                    "LAY_CHE_DO_PHIEN_POS" => "KET_QUA_CHE_DO_PHIEN_POS",
                    "LAY_PHIEN_DANG_NHAP_POS" => "KET_QUA_PHIEN_DANG_NHAP_POS",
                    "LAY_PHIEN_BAN_POS" => "KET_QUA_PHIEN_BAN_POS",
                    "DANG_XUAT_PHIEN_POS" => "KET_QUA_DANG_XUAT_PHIEN_POS",
                    _ => null
                };
                if (loaiPhanHoi == null) return;
                maYeuCau = goc.GetProperty("maYeuCau").GetString();
                if (!Guid.TryParse(maYeuCau, out _) ||
                    !Guid.TryParse(goc.GetProperty("uuid").GetString(), out var uuid) || uuid != _uuidThietBi)
                    return;
                object ketQua;
                if (lenh == "DANG_XUAT_PHIEN_POS")
                {
                    await DangXuatPhienPOSAsync();
                    ketQua = new { loai = loaiPhanHoi, maYeuCau, thanhCong = true };
                }
                else if (lenh == "LAY_PHIEN_BAN_POS")
                {
                    ketQua = new { loai = loaiPhanHoi, maYeuCau, thanhCong = true, phienBan = LayPhienBanPOS() };
                }
                else
                {
                    var taiKhoan = _taiKhoanPhien ?? throw new InvalidOperationException();
                    if (taiKhoan.UUID != uuid || !taiKhoan.Quyen.Contains("POS"))
                        throw new InvalidOperationException();
                    if (_cheDoPhien == "ONLINE")
                        await KiemTraPhienOnlineAsync(taiKhoan);
                    else if (_cheDoPhien != "OFFLINE" || !_xacThucOffline.DaCoXacThuc(taiKhoan.TenDN, uuid, taiKhoan.MaST, taiKhoan.MaPOS))
                        throw new InvalidOperationException();
                    if (lenh == "LAY_CHE_DO_PHIEN_POS")
                        ketQua = new { loai = loaiPhanHoi, maYeuCau, thanhCong = true, cheDo = _cheDoPhien };
                    else if (_cheDoPhien == "OFFLINE")
                        ketQua = new { loai = loaiPhanHoi, maYeuCau, thanhCong = true, phien = await LayPhienOfflineAsync(taiKhoan) };
                    else
                        throw new InvalidOperationException();
                }
                if (LaTrangMainScreen(_webView.Source?.AbsoluteUri) && !_closing.IsCancellationRequested)
                    _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(ketQua));
            }
            catch (Exception)
            {
                if (maYeuCau != null && loaiPhanHoi != null && !_closing.IsCancellationRequested && LaTrangMainScreen(_webView.Source?.AbsoluteUri))
                    _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { loai = loaiPhanHoi, maYeuCau, thanhCong = false, thongBao = "Không thể xử lý phiên POS. Vui lòng đăng nhập lại!" }));
            }
            finally { _dangXuLyMainScreen = false; }
        }
        // 17.1. Đối chiếu phiên Online bằng cookie WebView2 và API máy chủ.
        private async Task KiemTraPhienOnlineAsync(XacThucOfflineService.TaiKhoan taiKhoan)
        {
            var api = new Uri(_loginUri!, "/api/pos/auth/session");
            var cookies = await _webView.CoreWebView2.CookieManager.GetCookiesAsync(api.AbsoluteUri);
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(8) };
            using var req = new HttpRequestMessage(HttpMethod.Get, api);
            req.Headers.Add("X-POS-UUID", taiKhoan.UUID.ToString());
            req.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", cookies.Select(c => $"{c.Name}={c.Value}")));
            using var response = await http.SendAsync(req, _closing.Token);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_closing.Token));
            var goc = json.RootElement;
            if (!goc.GetProperty("hopLe").GetBoolean() || goc.GetProperty("maNV").GetString() != taiKhoan.MaNV ||
                goc.GetProperty("maST").GetString() != taiKhoan.MaST || goc.GetProperty("maPOS").GetString() != taiKhoan.MaPOS ||
                !Guid.TryParse(goc.GetProperty("uuid").GetString(), out var uuid) || uuid != taiKhoan.UUID)
                throw new InvalidOperationException();
        }
        // 17.2. Bổ sung thông tin hiển thị từ IndexedDB; quyền gốc lấy từ DPAPI.
        private async Task<object> LayPhienOfflineAsync(XacThucOfflineService.TaiKhoan taiKhoan)
        {
            var scope = JsonSerializer.Serialize(new { taiKhoan.MaNV, taiKhoan.MaST, taiKhoan.MaPOS });
            var script = "(async () => { const s = " + scope + ";" + """
                const db = window.POSIndexedDB;
                const nv = (await db.layTatCa('NHANVIEN')).find(x => x.MaNV === s.MaNV);
                const st = (await db.layTatCa('SIEUTHI')).find(x => x.MaST === s.MaST);
                const pos = (await db.layTatCa('POS')).find(x => x.MaST === s.MaST && x.MaPOS === s.MaPOS);
                const vt = (await db.layTatCa('VAITRO')).find(x => x.MaVaiTro === nv?.MaVaiTro);
                if (!nv || !st || !pos || !vt) return null;
                return { maVaiTro: nv.MaVaiTro, tenVaiTro: vt.TenVaiTro, tenST: st.TenST, tenPOS: pos.TenPOS };
                })()
                """;
            var raw = await _webView.CoreWebView2.CallDevToolsProtocolMethodAsync("Runtime.evaluate", JsonSerializer.Serialize(new { expression = script, awaitPromise = true, returnByValue = true })).WaitAsync(TimeSpan.FromSeconds(8), _closing.Token);
            using var json = JsonDocument.Parse(raw);
            var v = json.RootElement.GetProperty("result").GetProperty("value");
            if (v.ValueKind != JsonValueKind.Object || !LaTrangMainScreen(_webView.Source?.AbsoluteUri) || _taiKhoanPhien != taiKhoan)
                throw new InvalidOperationException();
            return new
            {
                hopLe = true,
                cheDo = "OFFLINE",
                maNV = taiKhoan.MaNV,
                tenNV = taiKhoan.HoTen,
                tenDN = taiKhoan.TenDN,
                maST = taiKhoan.MaST,
                maPOS = taiKhoan.MaPOS,
                uuid = taiKhoan.UUID,
                permissions = taiKhoan.Quyen,
                maVaiTro = v.GetProperty("maVaiTro").GetString(),
                tenVaiTro = v.GetProperty("tenVaiTro").GetString(),
                tenST = v.GetProperty("tenST").GetString(),
                tenPOS = v.GetProperty("tenPOS").GetString(),
                phienBanUngDung = LayPhienBanPOS()
            };
        }
        // 18. ĐĂNG XUẤT POS: KHÔNG XÓA INDEXEDDB HOẶC DPAPI
        private async Task DangXuatPhienPOSAsync()
        {
            XoaPhienTrongBoNho();
            var cookies = await _webView.CoreWebView2.CookieManager.GetCookiesAsync(_loginUri!.AbsoluteUri);
            foreach (var cookie in cookies)
                _webView.CoreWebView2.CookieManager.DeleteCookie(cookie);
        }
        // 19. LẤY PHIÊN BẢN ỨNG DỤNG
        private static string LayPhienBanPOS() => typeof(MainForm).Assembly.GetName().Version?.ToString() ?? Application.ProductVersion;
    }
}