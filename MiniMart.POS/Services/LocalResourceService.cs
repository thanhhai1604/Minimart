using Microsoft.Web.WebView2.Core;
namespace MiniMart.POS.Services
{
    public sealed class LocalResourceService : IDisposable
    {
        // ============================================================
        // 1. KHAI BÁO BIẾN VÀ THUỘC TÍNH
        // ============================================================
        private readonly string _baseDirectory = AppContext.BaseDirectory;
        private CoreWebView2? _webView;
        private Uri? _serverUri;
        private bool _disposed;
        // Trạng thái sử dụng tài nguyên ngoại tuyến.
        public bool IsOfflineMode { get; private set; }
        // ============================================================
        // 2. KHAI BÁO DANH SÁCH TÀI NGUYÊN LOCAL
        // ============================================================
        // Chỉ cung cấp các tài nguyên được khai báo trong danh sách.
        // Không cho phép WebView2 truy cập tùy ý các file trên máy tính.
        private static readonly Dictionary<string, string> ResourceMap =
            new(StringComparer.Ordinal)
            {
                // 2.1. Giao diện đăng nhập ngoại tuyến
                ["/POSClient/Login"] =
                    "OfflinePOS/LoginOffline.html",
                // 2.2. Giao diện màn hình chính ngoại tuyến
                ["/POSClient/MainScreen"] =
                    "OfflinePOS/MainScreenOffline.html",
                // 2.3. Hình ảnh và Icon
                ["/Images/Branding/favicon.ico"] =
                    "Assets/images/branding/MiniMart_POS.ico",
                ["/Images/Branding/Minimart_POS_Logo.png"] =
                    "Assets/images/branding/Minimart_POS_Logo.png",
                ["/Images/Branding/Minimart_POS_Machine.png"] =
                    "Assets/images/branding/Minimart_POS_Machine.png",
                // 2.4. CSS POS
                ["/css/POS/MainScreen.css"] =
                    "Assets/css/POS/MainScreen.css",
                // 2.5. JavaScript POS
                ["/js/POS/IndexedDB.js"] =
                    "Assets/js/POS/IndexedDB.js",
                ["/js/POS/DongBo.js"] =
                    "Assets/js/POS/DongBo.js",
                ["/js/POS/KetNoi.js"] =
                    "Assets/js/POS/KetNoi.js",
                ["/js/POS/XacThucOffline.js"] =
                    "Assets/js/POS/XacThucOffline.js",
                ["/js/POS/PhienDangNhap.js"] =
                    "Assets/js/POS/PhienDangNhap.js",
                ["/js/POS/MainScreen.js"] =
                    "Assets/js/POS/MainScreen.js",
                // 2.6. Bootstrap CSS
                ["/lib/bootstrap/dist/css/bootstrap.min.css"] =
                    "Assets/lib/bootstrap/dist/css/bootstrap.min.css",
                // 2.7. Bootstrap JavaScript
                ["/lib/bootstrap/dist/js/bootstrap.bundle.min.js"] =
                    "Assets/lib/bootstrap/dist/js/bootstrap.bundle.min.js"
            };
        // ============================================================
        // 3. KHỞI TẠO LOCAL RESOURCE SERVICE
        // ============================================================
        public void Initialize(
            CoreWebView2 webView,
            Uri serverUri)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(webView);
            ArgumentNullException.ThrowIfNull(serverUri);
            // Chỉ chấp nhận máy chủ sử dụng HTTPS.
            if (!serverUri.IsAbsoluteUri ||
                serverUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException(
                    "Máy chủ POS phải sử dụng HTTPS!",
                    nameof(serverUri));
            }
            // Hủy đăng ký cũ nếu Service đã được khởi tạo.
            Detach();
            _webView = webView;
            // Chỉ lưu Origin của máy chủ.
            // Ví dụ: https://localhost:7013
            _serverUri = new Uri(
                serverUri.GetLeftPart(UriPartial.Authority));
            IsOfflineMode = false;
            // Đăng ký xử lý yêu cầu tải tài nguyên WebView2.
            _webView.WebResourceRequested += OnWebResourceRequested;
            // Chỉ đăng ký các URL thuộc danh sách tài nguyên POS.
            foreach (var resource in ResourceMap.Keys)
            {
                string filter =
                    _serverUri.GetLeftPart(UriPartial.Authority)
                    + resource + "*";
                _webView.AddWebResourceRequestedFilter(
                    filter,
                    CoreWebView2WebResourceContext.All,
                    CoreWebView2WebResourceRequestSourceKinds.Document);
            }
        }
        // ============================================================
        // 4. THIẾT LẬP CHẾ ĐỘ ONLINE / OFFLINE
        // ============================================================
        public void SetOfflineMode(bool isOffline)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            IsOfflineMode = isOffline;
        }
        // ============================================================
        // 5. KIỂM TRA TÀI NGUYÊN LOCAL
        // ============================================================
        public bool IsReady()
        {
            return GetMissingResources().Count == 0;
        }
        // ============================================================
        // 6. LẤY DANH SÁCH TÀI NGUYÊN CÒN THIẾU
        // ============================================================
        public List<string> GetMissingResources()
        {
            List<string> missingResources = [];
            foreach (var relativePath in ResourceMap.Values)
            {
                string fullPath = GetLocalPath(relativePath);
                if (!File.Exists(fullPath))
                {
                    missingResources.Add(relativePath);
                }
            }
            return missingResources;
        }
        // ============================================================
        // 7. XÁC ĐỊNH ĐƯỜNG DẪN FILE LOCAL
        // ============================================================
        private string GetLocalPath(string relativePath)
        {
            return Path.Combine(
                _baseDirectory,
                relativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
        }
        // ============================================================
        // 8. KIỂM TRA ORIGIN CỦA MÁY CHỦ
        // ============================================================
        private bool IsValidOrigin(Uri requestUri)
        {
            if (_serverUri == null)
                return false;
            return requestUri.Scheme == _serverUri.Scheme &&
                   requestUri.Host == _serverUri.Host &&
                   requestUri.Port == _serverUri.Port;
        }
        // ============================================================
        // 9. XỬ LÝ YÊU CẦU TẢI TÀI NGUYÊN
        // ============================================================
        private void OnWebResourceRequested(
            object? sender,
            CoreWebView2WebResourceRequestedEventArgs e)
        {
            // 9.1. Không can thiệp khi POS đang Online.
            if (!IsOfflineMode ||
                _disposed ||
                _webView == null)
            {
                return;
            }
            // 9.2. Chỉ xử lý GET Request.
            if (!string.Equals(
                    e.Request.Method,
                    "GET",
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            // 9.3. Kiểm tra URL hợp lệ.
            if (!Uri.TryCreate(
                    e.Request.Uri,
                    UriKind.Absolute,
                    out var requestUri))
            {
                return;
            }
            // 9.4. Chỉ xử lý tài nguyên thuộc máy chủ POS.
            if (!IsValidOrigin(requestUri))
                return;
            string requestPath = requestUri.AbsolutePath;
            // 9.5. Không can thiệp vào API Backend.
            if (requestPath.StartsWith(
                    "/api/",
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            // 9.6. Chỉ xử lý tài nguyên có trong ResourceMap.
            if (!ResourceMap.TryGetValue(
                    requestPath,
                    out var relativePath))
            {
                return;
            }
            // 9.7. Kiểm tra yêu cầu tải trang Login Offline.
            if (requestPath == "/POSClient/Login")
            {
                if (requestUri.Query != "?mode=offline" ||
                    e.ResourceContext !=
                        CoreWebView2WebResourceContext.Document)
                {
                    return;
                }
            }
            // 9.8. Kiểm tra yêu cầu tải trang MainScreen Offline.
            if (requestPath == "/POSClient/MainScreen")
            {
                // Chỉ cho phép tải MainScreen dưới dạng trang HTML.
                if (e.ResourceContext !=
                    CoreWebView2WebResourceContext.Document)
                {
                    return;
                }
                // Chấp nhận đường dẫn mặc định hoặc chế độ Offline.
                if (!string.IsNullOrEmpty(requestUri.Query) &&
                    requestUri.Query != "?mode=offline")
                {
                    return;
                }
            }
            // 9.9. Xác định đường dẫn tài nguyên Local.
            string localPath = GetLocalPath(relativePath);
            // 9.10. Kiểm tra tài nguyên có tồn tại không.
            if (!File.Exists(localPath))
            {
                e.Response = CreateErrorResponse(
                    404,
                    "Not Found",
                    "Không tìm thấy tài nguyên ngoại tuyến.");
                return;
            }
            try
            {
                // 9.11. Đọc nội dung file Local.
                byte[] fileContent = File.ReadAllBytes(localPath);
                // Không Dispose Stream ngay tại đây vì WebView2
                // cần tiếp tục đọc nội dung Response.
                var stream = new MemoryStream(
                    fileContent,
                    writable: false);
                // 9.12. Xác định Content-Type.
                string contentType = GetContentType(localPath);
                // 9.13. Tạo HTTP Response từ tài nguyên Local.
                e.Response =
                    _webView.Environment.CreateWebResourceResponse(
                        stream,
                        200,
                        "OK",
                        $"Content-Type: {contentType}\r\n" +
                        "Cache-Control: no-store\r\n" +
                        "X-Content-Type-Options: nosniff\r\n");
            }
            catch (IOException)
            {
                e.Response = CreateErrorResponse(
                    500,
                    "Internal Server Error",
                    "Không thể đọc tài nguyên ngoại tuyến.");
            }
            catch (UnauthorizedAccessException)
            {
                e.Response = CreateErrorResponse(
                    403,
                    "Forbidden",
                    "Không có quyền đọc tài nguyên ngoại tuyến.");
            }
        }
        // ============================================================
        // 10. XÁC ĐỊNH CONTENT-TYPE
        // ============================================================
        private static string GetContentType(string filePath)
        {
            return Path.GetExtension(filePath)
                .ToLowerInvariant() switch
            {
                ".html" => "text/html; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".js" => "application/javascript; charset=utf-8",
                ".json" => "application/json; charset=utf-8",
                ".png" => "image/png",
                ".jpg" => "image/jpeg",
                ".jpeg" => "image/jpeg",
                ".ico" => "image/x-icon",
                ".svg" => "image/svg+xml",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".woff" => "font/woff",
                ".woff2" => "font/woff2",
                ".ttf" => "font/ttf",
                _ => "application/octet-stream"
            };
        }
        // ============================================================
        // 11. TẠO RESPONSE THÔNG BÁO LỖI
        // ============================================================
        private CoreWebView2WebResourceResponse CreateErrorResponse(
            int statusCode,
            string reasonPhrase,
            string message)
        {
            if (_webView == null)
            {
                throw new InvalidOperationException(
                    "WebView2 chưa được khởi tạo.");
            }
            byte[] content =
                System.Text.Encoding.UTF8.GetBytes(message);
            var stream = new MemoryStream(
                content,
                writable: false);
            return _webView.Environment.CreateWebResourceResponse(
                stream,
                statusCode,
                reasonPhrase,
                "Content-Type: text/plain; charset=utf-8\r\n" +
                "Cache-Control: no-store\r\n" +
                "X-Content-Type-Options: nosniff\r\n");
        }
        // ============================================================
        // 12. HỦY ĐĂNG KÝ WEBVIEW2
        // ============================================================
        private void Detach()
        {
            IsOfflineMode = false;
            if (_webView != null)
            {
                // Hủy đăng ký Event.
                _webView.WebResourceRequested -=
                    OnWebResourceRequested;
                // Hủy các Filter đã đăng ký.
                if (_serverUri != null)
                {
                    foreach (var resource in ResourceMap.Keys)
                    {
                        string filter =
                            _serverUri.GetLeftPart(
                                UriPartial.Authority)
                            + resource + "*";
                        _webView.RemoveWebResourceRequestedFilter(
                            filter,
                            CoreWebView2WebResourceContext.All,
                            CoreWebView2WebResourceRequestSourceKinds.Document);
                    }
                }
            }
            _webView = null;
            _serverUri = null;
        }
        // ============================================================
        // 13. GIẢI PHÓNG TÀI NGUYÊN
        // ============================================================
        public void Dispose()
        {
            if (_disposed)
                return;
            Detach();
            _disposed = true;
        }
    }
}