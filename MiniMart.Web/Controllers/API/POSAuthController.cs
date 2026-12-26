using System.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Models;
using MiniMart.Web.DTOs;
using Npgsql;
namespace MiniMart.Web.Controllers.Api;

[ApiController]
[Route("api/pos/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class POSAuthController(MiniMartDbContext context) : ControllerBase
{
    // 1. Khai báo thành phần sử dụng
    private readonly MiniMartDbContext _context = context;
    private readonly PasswordHasher<NhanVien> _passwordHasher = new();
    private const int PhienBanCauTruc = 1;
    private static readonly TimeSpan MuiGioVietNam = TimeSpan.FromHours(7);
    private static readonly string[] KhoaSessionPOS =
    [
        "POS.MaNV",
        "POS.MaST",
        "POS.MaPOS",
        "POS.UUID"
    ];
    // 2. Xóa phiên đăng nhập POS
    private void XoaPhienPOS()
    {
        foreach (var key in KhoaSessionPOS)
        {
            HttpContext.Session.Remove(key);
        }
    }
    // 3. Trả về kết quả đăng nhập thất bại
    private ActionResult<POSLoginResponse> LoiDangNhap(int statusCode, string code, string message, bool isTimeout = false)
    {
        return StatusCode(statusCode, new POSLoginResponse
        {
            Success = false,
            IsTimeout = isTimeout,
            Code = code,
            Message = message
        });
    }
    // 4. Kiểm tra UUID thiết bị
    private bool LayUUID(out Guid uuid)
    {
        return Guid.TryParse(Request.Headers["X-POS-UUID"].ToString(), out uuid)
            && uuid != Guid.Empty
            && uuid != Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
    }
    // 5. Lấy thời gian máy chủ GMT+7
    private static DateTimeOffset LayThoiGianMayChu()
    {
        return DateTimeOffset.UtcNow.ToOffset(MuiGioVietNam);
    }
    // 6. API đăng nhập POS
    // POST: /api/pos/auth/login
    [HttpPost("login")]
    public async Task<ActionResult<POSLoginResponse>> Login([FromBody] POSLoginRequest request, CancellationToken ct)
    {
        XoaPhienPOS();
        // 6.1. Kiểm tra dữ liệu đầu vào
        if (request == null || string.IsNullOrWhiteSpace(request.TenDN))
        {
            return LoiDangNhap(400, "INVALID_INPUT", "Vui lòng nhập tên đăng nhập!");
        }
        if (string.IsNullOrWhiteSpace(request.MatKhau))
        {
            return LoiDangNhap(400, "INVALID_INPUT", "Vui lòng nhập mật khẩu!");
        }
        if (request.TenDN.Length > 256 || request.MatKhau.Length > 1024)
        {
            return LoiDangNhap(400, "INVALID_INPUT", "Thông tin đăng nhập không hợp lệ!");
        }
        // 6.2. Kiểm tra UUID
        if (!LayUUID(out var uuid))
        {
            return LoiDangNhap(400, "INVALID_UUID", "Không thể xác định UUID của thiết bị POS!");
        }
        try
        {
            await using var giaoDich = await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            // 6.3. Kiểm tra cấu hình POS
            var terminal = await _context.POS.AsNoTracking()
                .SingleOrDefaultAsync(p => p.UUID == uuid && p.TrangThai == 1, ct);
            if (terminal == null)
            {
                return LoiDangNhap(403, "POS_NOT_CONFIGURED", "Thiết bị POS chưa được cấu hình!");
            }
            var maST = terminal.MaST;
            var maPOS = terminal.MaPOS;
            // 6.4. Kiểm tra thông tin thiết bị
            if (!string.IsNullOrWhiteSpace(request.MaST) && request.MaST.Trim() != maST)
            {
                return LoiDangNhap(403, "STORE_FORBIDDEN", "Siêu thị không khớp với cấu hình thiết bị POS!");
            }
            if (!string.IsNullOrWhiteSpace(request.MaPOS) && request.MaPOS.Trim() != maPOS)
            {
                return LoiDangNhap(403, "POS_FORBIDDEN", "Mã POS không khớp với cấu hình thiết bị!");
            }
            // 6.5. Tìm kiếm nhân viên
            var tenDN = request.TenDN.Trim();
            var nhanVien = await _context.NhanViens.AsNoTracking()
                .FirstOrDefaultAsync(nv => nv.TenDN == tenDN, ct);
            if (nhanVien == null || string.IsNullOrEmpty(nhanVien.MatKhau))
            {
                return LoiDangNhap(401, "INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không chính xác!");
            }
            // 6.6. Xác thực mật khẩu
            var verifyResult = _passwordHasher.VerifyHashedPassword(nhanVien, nhanVien.MatKhau, request.MatKhau);
            if (verifyResult == PasswordVerificationResult.Failed)
            {
                return LoiDangNhap(401, "INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không chính xác!");
            }
            // 6.7. Kiểm tra trạng thái tài khoản
            if (nhanVien.TrangThai != 1)
            {
                return LoiDangNhap(403, "ACCOUNT_INACTIVE", "Tài khoản đã bị khóa hoặc ngừng hoạt động!");
            }
            // 6.8. Kiểm tra siêu thị
            var sieuThi = await _context.SieuThis.AsNoTracking()
                .FirstOrDefaultAsync(st => st.MaST == maST, ct);
            if (sieuThi == null || sieuThi.TrangThai != 1)
            {
                return LoiDangNhap(403, "STORE_INACTIVE", "Siêu thị trực thuộc POS đã ngừng hoạt động!");
            }
            // 6.9. Kiểm tra phạm vi nhân viên
            if (nhanVien.MaST != null && nhanVien.MaST != maST)
            {
                return LoiDangNhap(403, "STORE_FORBIDDEN", $"Bạn không có quyền đăng nhập POS tại siêu thị: {maST} - {sieuThi.TenST}!");
            }
            // 6.10. Lấy thông tin vai trò
            var tenVaiTro = await _context.VaiTros.AsNoTracking()
                .Where(x => x.MaVaiTro == nhanVien.MaVaiTro)
                .Select(x => x.TenVaiTro)
                .FirstOrDefaultAsync(ct);
            // 6.11. Lấy danh sách quyền POS
            var permissions = await _context.VaiTroPhanQuyens.AsNoTracking()
                .Where(x => x.MaVaiTro == nhanVien.MaVaiTro &&
                    _context.PhanQuyens.Any(q =>
                        q.MaPQ == x.MaPQ &&
                        (q.NenTang == "POS" || q.MaPQ == "POS")))
                .Select(x => x.MaPQ)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(ct);
            if (!permissions.Contains("POS"))
            {
                return LoiDangNhap(403, "NO_POS_PERMISSION", "Bạn không có quyền đăng nhập POS!");
            }
            // 6.12. Lấy phiên bản dữ liệu
            var phienBan = await _context.POSPhienBanDuLieus.AsNoTracking()
                .SingleOrDefaultAsync(x => x.MaPhienBan == 1, ct);
            if (phienBan == null)
            {
                return LoiDangNhap(503, "SYNC_NOT_CONFIGURED", "Hệ thống chưa được cấu hình phiên bản đồng bộ POS!");
            }
            // 6.13. Thông tin thiết bị POS
            var posList = new List<POSTerminalDTO>
            {
                new()
                {
                    MaST = maST,
                    MaPOS = maPOS,
                    TenPOS = terminal.TenPOS ?? string.Empty,
                    TrangThaiSuDung = terminal.TrangThai
                }
            };
            // 6.14. Thông tin nhân viên
            var user = new POSUserDTO
            {
                MaNV = nhanVien.MaNV ?? string.Empty,
                HoTen = nhanVien.HoTen ?? string.Empty,
                TenDN = nhanVien.TenDN ?? string.Empty,
                MaST = maST,
                TenST = sieuThi.TenST ?? maST,
                MaVaiTro = nhanVien.MaVaiTro ?? string.Empty,
                TenVaiTro = tenVaiTro ?? string.Empty,
                Permissions = permissions
            };
            // 6.15. Thông tin phiên bản Offline
            var xacThucOffline = new POSThongTinXacThucOfflineDTO
            {
                UUID = uuid,
                MaST = maST,
                MaPOS = maPOS,
                PhienBanCauTruc = PhienBanCauTruc,
                PhienBanDuLieu = phienBan.PhienBan,
                PhienBanToiThieu = phienBan.PhienBanToiThieu,
                ChoPhepOffline = Request.IsHttps,
                ThoiGianMayChu = LayThoiGianMayChu()
            };
            await giaoDich.CommitAsync(ct);
            // 6.16. Lưu Session POS
            HttpContext.Session.SetString("POS.MaNV", user.MaNV);
            HttpContext.Session.SetString("POS.MaST", maST);
            HttpContext.Session.SetString("POS.MaPOS", maPOS);
            HttpContext.Session.SetString("POS.UUID", uuid.ToString());
            // 6.17. Trả kết quả đăng nhập
            return Ok(new POSLoginResponse
            {
                Success = true,
                IsTimeout = false,
                Code = "OK",
                Message = "Đăng nhập POS thành công.",
                User = user,
                PosList = posList,
                XacThucOffline = xacThucOffline
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            XoaPhienPOS();
            throw;
        }
        catch (Exception ex) when (IsDatabaseTimeoutException(ex))
        {
            XoaPhienPOS();
            return LoiDangNhap(504, "DB_TIMEOUT", "Kết nối cơ sở dữ liệu quá thời gian chờ!", true);
        }
        catch (NpgsqlException)
        {
            XoaPhienPOS();
            return LoiDangNhap(503, "DB_UNAVAILABLE", "Không thể kết nối cơ sở dữ liệu!");
        }
    }
    // 7. API đồng bộ dữ liệu xác thực Offline
    // POST: /api/pos/auth/dongbooffline
    [HttpPost("dongbooffline")]
    public async Task<IActionResult> DongBoOffline([FromBody] POSLoginRequest request, CancellationToken ct)
    {
        // 7.1. Chỉ cho phép kết nối HTTPS
        if (!Request.IsHttps)
        {
            return LoiDongBoOffline(403, "HTTPS_REQUIRED", "Yêu cầu kết nối HTTPS!");
        }
        // 7.2. Kiểm tra thông tin xác thực
        if (request == null ||
            string.IsNullOrWhiteSpace(request.TenDN) ||
            string.IsNullOrWhiteSpace(request.MatKhau) ||
            request.TenDN.Length > 256 ||
            request.MatKhau.Length > 1024)
        {
            return LoiDongBoOffline(400, "INVALID_INPUT", "Thông tin xác thực không hợp lệ!");
        }
        // 7.3. Kiểm tra Session POS
        var maNV = HttpContext.Session.GetString("POS.MaNV");
        var maST = HttpContext.Session.GetString("POS.MaST");
        var maPOS = HttpContext.Session.GetString("POS.MaPOS");
        if (string.IsNullOrWhiteSpace(maNV) ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS) ||
            !Guid.TryParse(HttpContext.Session.GetString("POS.UUID"), out var uuidSession))
        {
            return LoiDongBoOffline(401, "INVALID_SESSION", "Phiên đăng nhập POS không hợp lệ!");
        }
        // 7.4. Kiểm tra UUID
        if (!LayUUID(out var uuid) || uuid != uuidSession)
        {
            return LoiDongBoOffline(403, "INVALID_DEVICE", "Thiết bị POS không hợp lệ!");
        }
        if ((!string.IsNullOrWhiteSpace(request.MaST) && request.MaST.Trim() != maST) ||
            (!string.IsNullOrWhiteSpace(request.MaPOS) && request.MaPOS.Trim() != maPOS))
        {
            return LoiDongBoOffline(403, "INVALID_DEVICE", "Thông tin POS không khớp!");
        }
        try
        {
            await using var giaoDich = await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            // 7.5. Kiểm tra thiết bị POS
            var posHopLe = await _context.POS.AsNoTracking()
                .AnyAsync(x => x.MaST == maST &&
                    x.MaPOS == maPOS &&
                    x.UUID == uuid &&
                    x.TrangThai == 1, ct);
            var sieuThi = await _context.SieuThis.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MaST == maST && x.TrangThai == 1, ct);
            if (!posHopLe || sieuThi == null)
            {
                XoaPhienPOS();
                return LoiDongBoOffline(403, "ACCESS_DENIED", "Thiết bị hoặc siêu thị không còn hợp lệ!");
            }
            // 7.6. Kiểm tra lại nhân viên đang đăng nhập
            var nhanVien = await _context.NhanViens.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MaNV == maNV &&
                    x.TenDN == request.TenDN.Trim() &&
                    x.TrangThai == 1 &&
                    (x.MaST == null || x.MaST == maST) &&
                    _context.VaiTroPhanQuyens.Any(q =>
                        q.MaVaiTro == x.MaVaiTro &&
                        q.MaPQ == "POS"), ct);
            if (nhanVien == null || string.IsNullOrEmpty(nhanVien.MatKhau))
            {
                XoaPhienPOS();
                return LoiDongBoOffline(403, "ACCESS_DENIED", "Tài khoản không còn quyền truy cập POS!");
            }
            var verifyResult = _passwordHasher.VerifyHashedPassword(nhanVien, nhanVien.MatKhau, request.MatKhau);
            if (verifyResult == PasswordVerificationResult.Failed)
            {
                XoaPhienPOS();
                return LoiDongBoOffline(401, "INVALID_CREDENTIALS", "Thông tin xác thực không chính xác!");
            }
            // 7.7. Lấy phiên bản dữ liệu
            var phienBan = await _context.POSPhienBanDuLieus.AsNoTracking()
                .SingleOrDefaultAsync(x => x.MaPhienBan == 1, ct);
            if (phienBan == null)
            {
                return LoiDongBoOffline(503, "SYNC_NOT_CONFIGURED", "Chưa cấu hình phiên bản đồng bộ POS!");
            }
            // 7.8. Lấy thông tin tài khoản đủ quyền POS
            var danhSachNhanVien = await _context.NhanViens.AsNoTracking()
                .Where(x => x.TrangThai == 1 &&
                    (x.MaST == null || x.MaST == maST) &&
                    _context.VaiTroPhanQuyens.Any(q =>
                        q.MaVaiTro == x.MaVaiTro &&
                        q.MaPQ == "POS"))
                .OrderBy(x => x.MaNV)
                .Select(x => new
                {
                    x.MaNV,
                    x.HoTen,
                    x.TenDN,
                    x.MaVaiTro,
                    x.TrangThai
                })
                .ToListAsync(ct);
            // 7.9. Lấy danh sách vai trò
            var danhSachMaVaiTro = danhSachNhanVien
                .Select(x => x.MaVaiTro)
                .Distinct()
                .ToList();
            var danhSachVaiTro = await _context.VaiTros.AsNoTracking()
                .Where(x => danhSachMaVaiTro.Contains(x.MaVaiTro))
                .Select(x => new
                {
                    x.MaVaiTro,
                    x.TenVaiTro
                })
                .ToListAsync(ct);
            // 7.10. Lấy danh sách phân quyền
            var danhSachQuyen = await _context.VaiTroPhanQuyens.AsNoTracking()
                .Where(x => danhSachMaVaiTro.Contains(x.MaVaiTro) &&
                    _context.PhanQuyens.Any(q =>
                        q.MaPQ == x.MaPQ &&
                        (q.NenTang == "POS" || q.MaPQ == "POS")))
                .Select(x => new
                {
                    x.MaVaiTro,
                    x.MaPQ
                })
                .ToListAsync(ct);
            // 7.11. Tạo danh sách tài khoản Offline
            var danhSachTaiKhoan = danhSachNhanVien.Select(x => new
            {
                x.MaNV,
                x.HoTen,
                x.TenDN,
                MaST = maST,
                sieuThi.TenST,
                x.MaVaiTro,
                TenVaiTro = danhSachVaiTro
                    .FirstOrDefault(v => v.MaVaiTro == x.MaVaiTro)?.TenVaiTro ?? string.Empty,
                x.TrangThai,
                Permissions = danhSachQuyen
                    .Where(q => q.MaVaiTro == x.MaVaiTro)
                    .Select(q => q.MaPQ)
                    .Distinct()
                    .OrderBy(q => q)
                    .ToList()
            }).ToList();
            // 7.12. Tạo Password Hash riêng cho tài khoản đang xác thực
            // Không xuất Password Hash của các tài khoản khác từ Database.
            var duLieuKiemChung = _passwordHasher.HashPassword(nhanVien, request.MatKhau);
            var thoiGianMayChu = LayThoiGianMayChu();
            await giaoDich.CommitAsync(ct);
            // 7.13. Trả dữ liệu cho WinForms lưu bằng DPAPI
            return Ok(new
            {
                thanhCong = true,
                thongBao = "Đồng bộ dữ liệu xác thực thành công.",
                uuid,
                maST,
                maPOS,
                phienBanCauTruc = PhienBanCauTruc,
                phienBanMucTieu = phienBan.PhienBan,
                thoiGianMayChu,
                thoiGianHetHan = thoiGianMayChu.AddHours(24),
                soLuongTaiKhoan = danhSachTaiKhoan.Count,
                danhSachTaiKhoan,
                xacThuc = new
                {
                    nhanVien.MaNV,
                    nhanVien.TenDN,
                    duLieuKiemChung
                }
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (IsDatabaseTimeoutException(ex))
        {
            return LoiDongBoOffline(504, "DB_TIMEOUT", "Kết nối cơ sở dữ liệu quá thời gian chờ!");
        }
        catch (NpgsqlException)
        {
            return LoiDongBoOffline(503, "DB_UNAVAILABLE", "Không thể kết nối cơ sở dữ liệu!");
        }
    }
    // 8. Trả kết quả đồng bộ Offline thất bại
    private ObjectResult LoiDongBoOffline(int statusCode, string maLoi, string thongBao)
    {
        return StatusCode(statusCode, new
        {
            thanhCong = false,
            maLoi,
            thongBao
        });
    }
    // 9. API lấy thông tin phiên đăng nhập Online
    // GET: /api/pos/auth/session
    [HttpGet("session")]
    public async Task<IActionResult> GetSession(CancellationToken ct)
    {
        // 9.1. Chỉ cho phép kết nối HTTPS
        if (!Request.IsHttps)
        {
            return LoiPhienDangNhap(403, "HTTPS_REQUIRED", "Yêu cầu kết nối HTTPS!");
        }
        // 9.2. Lấy thông tin Session POS
        var maNV = HttpContext.Session.GetString("POS.MaNV");
        var maST = HttpContext.Session.GetString("POS.MaST");
        var maPOS = HttpContext.Session.GetString("POS.MaPOS");
        if (string.IsNullOrWhiteSpace(maNV) ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS) ||
            !Guid.TryParse(HttpContext.Session.GetString("POS.UUID"), out var uuidSession))
        {
            XoaPhienPOS();
            return LoiPhienDangNhap(401, "INVALID_SESSION", "Phiên đăng nhập POS không hợp lệ hoặc đã hết hạn!");
        }
        // 9.3. Kiểm tra UUID của thiết bị
        if (!LayUUID(out var uuid) || uuid != uuidSession)
        {
            return LoiPhienDangNhap(403, "INVALID_DEVICE", "Thiết bị không khớp với phiên đăng nhập POS!");
        }
        try
        {
            await using var giaoDich = await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            // 9.4. Kiểm tra trạng thái cấu hình POS
            var terminal = await _context.POS.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.MaST == maST &&
                    x.MaPOS == maPOS &&
                    x.UUID == uuid &&
                    x.TrangThai == 1, ct);
            if (terminal == null)
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "POS_NOT_CONFIGURED", "Thiết bị POS không còn được liên kết với hệ thống!");
            }
            // 9.5. Kiểm tra trạng thái siêu thị
            var sieuThi = await _context.SieuThis.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MaST == maST && x.TrangThai == 1, ct);
            if (sieuThi == null)
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "STORE_INACTIVE", "Siêu thị trực thuộc POS đã ngừng hoạt động!");
            }
            // 9.6. Kiểm tra thông tin nhân viên
            var nhanVien = await _context.NhanViens.AsNoTracking()
                .Where(x => x.MaNV == maNV)
                .Select(x => new
                {
                    x.MaNV,
                    x.HoTen,
                    x.TenDN,
                    x.MaST,
                    x.MaVaiTro,
                    x.TrangThai
                })
                .FirstOrDefaultAsync(ct);
            if (nhanVien == null || nhanVien.TrangThai != 1)
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "ACCOUNT_INACTIVE", "Tài khoản đã bị khóa hoặc ngừng hoạt động!");
            }
            // 9.7. Kiểm tra phạm vi siêu thị của nhân viên
            if (nhanVien.MaST != null && nhanVien.MaST != maST)
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "STORE_FORBIDDEN", "Nhân viên không còn quyền truy cập POS tại siêu thị này!");
            }
            // 9.8. Kiểm tra vai trò của nhân viên
            if (string.IsNullOrWhiteSpace(nhanVien.MaVaiTro))
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "INVALID_ROLE", "Tài khoản chưa được phân quyền vai trò!");
            }
            var vaiTro = await _context.VaiTros.AsNoTracking()
                .Where(x => x.MaVaiTro == nhanVien.MaVaiTro)
                .Select(x => new
                {
                    x.MaVaiTro,
                    x.TenVaiTro
                })
                .FirstOrDefaultAsync(ct);
            if (vaiTro == null)
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "INVALID_ROLE", "Vai trò của nhân viên không còn hợp lệ!");
            }
            // 9.9. Lấy danh sách quyền POS hiện tại
            var permissions = await _context.VaiTroPhanQuyens.AsNoTracking()
                .Where(x => x.MaVaiTro == nhanVien.MaVaiTro &&
                    _context.PhanQuyens.Any(q =>
                        q.MaPQ == x.MaPQ &&
                        (q.NenTang == "POS" || q.MaPQ == "POS")))
                .Select(x => x.MaPQ)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(ct);
            // 9.10. Kiểm tra quyền truy cập POS
            if (!permissions.Contains("POS"))
            {
                XoaPhienPOS();
                return LoiPhienDangNhap(403, "NO_POS_PERMISSION", "Tài khoản không còn quyền truy cập POS!");
            }
            await giaoDich.CommitAsync(ct);
            // 9.11. Trả thông tin phiên đăng nhập Online
            return Ok(new
            {
                hopLe = true,
                cheDo = "ONLINE",
                maNV = nhanVien.MaNV ?? string.Empty,
                tenNV = nhanVien.HoTen ?? string.Empty,
                tenDN = nhanVien.TenDN ?? string.Empty,
                maVaiTro = vaiTro.MaVaiTro,
                tenVaiTro = vaiTro.TenVaiTro ?? string.Empty,
                maST,
                tenST = sieuThi.TenST ?? maST,
                maPOS,
                tenPOS = terminal.TenPOS ?? string.Empty,
                uuid,
                phienBanUngDung = string.Empty,
                permissions,
                thoiGianMayChu = LayThoiGianMayChu()
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (IsDatabaseTimeoutException(ex))
        {
            return LoiPhienDangNhap(504, "DB_TIMEOUT", "Kết nối cơ sở dữ liệu quá thời gian chờ!");
        }
        catch (NpgsqlException)
        {
            return LoiPhienDangNhap(503, "DB_UNAVAILABLE", "Không thể kết nối cơ sở dữ liệu!");
        }
    }
    // 10. Trả kết quả kiểm tra phiên đăng nhập thất bại
    private ObjectResult LoiPhienDangNhap(int statusCode, string maLoi, string thongBao)
    {
        return StatusCode(statusCode, new
        {
            hopLe = false,
            maLoi,
            thongBao
        });
    }
    // 11. API đăng xuất POS
    // POST: /api/pos/auth/logout
    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        XoaPhienPOS();
        return Ok(new
        {
            success = true
        });
    }
    // 12. Kiểm tra lỗi Database Timeout
    private static bool IsDatabaseTimeoutException(Exception ex)
    {
        Exception? current = ex;
        while (current != null)
        {
            if (current is TimeoutException)
            {
                return true;
            }
            if (current.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            current = current.InnerException;
        }
        return false;
    }
}