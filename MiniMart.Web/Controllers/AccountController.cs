using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;
using Npgsql;

namespace MiniMart.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly MiniMartDbContext _context;
        private readonly IPasswordHasher<NhanVien> _passwordHasher;

        public AccountController(MiniMartDbContext context)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<NhanVien>();
        }

        // ==========================================================
        // 1. ĐĂNG NHẬP BACK OFFICE
        // ==========================================================
        // 1.1. Hiển thị trang đăng nhập (GET).
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        // 1.2. Xử lý đăng nhập (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                // 1.2.1. Tìm nhân viên theo tên đăng nhập.
                var nhanVien = await _context.NhanViens.FirstOrDefaultAsync(nv => nv.TenDN == model.TenDN);

                // 1.2.2. Kiểm tra mật khẩu.
                bool matKhauHopLe = false;
                if (nhanVien != null && !string.IsNullOrEmpty(nhanVien.MatKhau))
                {
                    var ketQua = _passwordHasher.VerifyHashedPassword(nhanVien, nhanVien.MatKhau, model.MatKhau);
                    matKhauHopLe = ketQua != PasswordVerificationResult.Failed;
                }

                if (nhanVien != null && matKhauHopLe)
                {
                    // 1.2.3. Kiểm tra trạng thái hoạt động của tài khoản.
                    if (nhanVien.TrangThai != 1)
                    {
                        TempData["ShowLoginErrorModal"] = true;
                        return View(model);
                    }

                    // 1.2.4. Lấy danh sách quyền của vai trò.
                    var permissions = await _context.Database
                        .SqlQueryRaw<string>("SELECT \"MaPQ\" FROM \"VAITRO_PHANQUYEN\" WHERE \"MaVaiTro\" = {0}", nhanVien.MaVaiTro ?? "")
                        .ToListAsync();

                    // 1.2.5. Kiểm tra quyền truy cập Back Office.
                    if (!permissions.Contains("WEB"))
                    {
                        TempData["ShowLoginErrorModal"] = true;
                        return View(model);
                    }

                    // 1.2.6. Lấy thông tin siêu thị của nhân viên.
                    string tenST = "Tất cả siêu thị";
                    if (!string.IsNullOrEmpty(nhanVien.MaST))
                    {
                        var sieuThi = await _context.SieuThis.FindAsync(nhanVien.MaST);
                        if (sieuThi != null) tenST = sieuThi.TenST;
                    }

                    // 1.2.7. Lấy thông tin vai trò của nhân viên.
                    string tenVaiTro = "Chưa phân vai trò";
                    if (!string.IsNullOrEmpty(nhanVien.MaVaiTro))
                    {
                        var vaiTro = await _context.VaiTros.FindAsync(nhanVien.MaVaiTro);
                        if (vaiTro != null) tenVaiTro = vaiTro.TenVaiTro;
                    }

                    // 1.2.8. Lưu thông tin đăng nhập và phân quyền vào Session.
                    HttpContext.Session.SetObjectAsJson("UserPermissions", permissions);
                    HttpContext.Session.SetString("MaNV", nhanVien.MaNV);
                    HttpContext.Session.SetString("HoTen", nhanVien.HoTen);
                    HttpContext.Session.SetString("TenDN", nhanVien.TenDN);
                    HttpContext.Session.SetString("ChucVu", tenVaiTro);
                    HttpContext.Session.SetString("TenST", tenST);
                    HttpContext.Session.SetString("MaST", string.IsNullOrEmpty(nhanVien.MaST) ? "ALL" : nhanVien.MaST);

                    // 1.2.9. Điều hướng theo quyền truy cập trang Tổng quan.
                    // Có quyền WEB_TONGQUAN: chuyển đến Home/Index.
                    // Không có quyền WEB_TONGQUAN: chuyển đến Account/Profile.
                    if (permissions.Contains("WEB_TONGQUAN"))
                    {
                        return RedirectToAction("Index", "Home");
                    }
                    else
                    {
                        return RedirectToAction("Profile", "Account");
                    }
                }

                // 1.2.10. Thông báo sai tên đăng nhập hoặc mật khẩu.
                ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không chính xác.");
                return View(model);
            }
            catch (Exception ex) when (IsDatabaseTimeoutException(ex))
            {
                // Hiển thị popup khi không thể kết nối Database.
                TempData["ShowDbTimeoutModal"] = true;
                return View(model);
            }
        }

        // ==========================================================
        // 2. KIỂM TRA LỖI KẾT NỐI DATABASE
        // ==========================================================
        private static bool IsDatabaseTimeoutException(Exception ex)
        {
            Exception? current = ex;
            while (current != null)
            {
                if (current is TimeoutException || current is NpgsqlException)
                {
                    return true;
                }

                if (current.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                    current.Message.Contains("transient failure", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                current = current.InnerException;
            }

            return false;
        }

        // ==========================================================
        // 3. KIỂM TRA PHÂN QUYỀN
        // ==========================================================
        private bool CoQuyen(string maPQ)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return false;

            var danhSachQuyen = HttpContext.Session.GetObjectFromJson<List<string>>("UserPermissions");

            return danhSachQuyen != null
                && danhSachQuyen.Contains("WEB")
                && danhSachQuyen.Contains(maPQ);
        }

        // Chặn truy cập trực tiếp vào Profile khi không có quyền.
        private IActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString("ShowDirectLinkError", "true");

            // Chưa đăng nhập: chuyển về trang Login.
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            // Có quyền Tổng quan: chuyển về Home/Index.
            if (CoQuyen("WEB_TONGQUAN"))
                return RedirectToAction("Index", "Home");

            // Không có trang hợp lệ để điều hướng: xóa Session Back Office.
            return ChanPhienDangNhap();
        }

        // Xử lý Session Back Office không còn hợp lệ.
        private IActionResult ChanPhienDangNhap()
        {
            HttpContext.Session.Remove("UserPermissions");
            HttpContext.Session.Remove("MaNV");
            HttpContext.Session.Remove("HoTen");
            HttpContext.Session.Remove("TenDN");
            HttpContext.Session.Remove("ChucVu");
            HttpContext.Session.Remove("TenST");
            HttpContext.Session.Remove("MaST");

            // Thiết lập hiển thị Popup 02 tại trang Login.
            HttpContext.Session.SetString("ShowDirectLinkError", "true");

            return RedirectToAction("Login", "Account");
        }

        // ==========================================================
        // 4. TÀI KHOẢN CÁ NHÂN (PROFILE)
        // ==========================================================
        // 4.1. Hiển thị thông tin tài khoản (GET).
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            // Kiểm tra trạng thái đăng nhập và quyền truy cập Profile.
            if (!CoQuyen("WEB_HT_TAIKHOAN"))
                return ChanDirectLink();

            var maNV = HttpContext.Session.GetString("MaNV");

            // Lấy thông tin nhân viên đang đăng nhập.
            var nhanVien = await _context.NhanViens
                .AsNoTracking()
                .Include(nv => nv.VaiTro)
                .Include(nv => nv.SieuThi)
                .FirstOrDefaultAsync(nv => nv.MaNV == maNV);

            if (nhanVien == null)
                return ChanPhienDangNhap();

            return View(nhanVien);
        }

        // 4.2. Cập nhật thông tin tài khoản (POST).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(NhanVien input, string? matKhauHienTai, string? xacNhanMatKhau)
        {
            // 4.2.1. Kiểm tra trạng thái đăng nhập và quyền truy cập Profile.
            if (!CoQuyen("WEB_HT_TAIKHOAN"))
                return ChanDirectLink();

            var maNV = HttpContext.Session.GetString("MaNV");

            // 4.2.2. Lấy thông tin nhân viên đang đăng nhập.
            var nhanVien = await _context.NhanViens
                .Include(nv => nv.VaiTro)
                .Include(nv => nv.SieuThi)
                .FirstOrDefaultAsync(nv => nv.MaNV == maNV);

            if (nhanVien == null)
                return ChanPhienDangNhap();

            // 4.2.3. Kiểm tra số điện thoại.
            ModelState.Clear();
            var soDT = input.SoDT?.Trim();

            if (!string.IsNullOrEmpty(soDT) && (soDT.Length > 10 || !soDT.All(char.IsDigit)))
            {
                ModelState.AddModelError("SoDT", "Số điện thoại chỉ gồm tối đa 10 chữ số.");
            }

            // 4.2.4. Xác định người dùng có yêu cầu đổi mật khẩu hay không.
            var matKhauMoi = input.MatKhau;
            bool doiMatKhau = !string.IsNullOrEmpty(matKhauHienTai)
                           || !string.IsNullOrEmpty(matKhauMoi)
                           || !string.IsNullOrEmpty(xacNhanMatKhau);

            // 4.2.5. Kiểm tra thông tin đổi mật khẩu.
            if (doiMatKhau)
            {
                // Kiểm tra mật khẩu hiện tại.
                if (string.IsNullOrEmpty(matKhauHienTai))
                    ModelState.AddModelError("matKhauHienTai", "Vui lòng nhập mật khẩu hiện tại.");

                // Kiểm tra mật khẩu mới.
                if (string.IsNullOrEmpty(matKhauMoi))
                    ModelState.AddModelError("MatKhau", "Vui lòng nhập mật khẩu mới.");
                else if (matKhauMoi.Length < 6)
                    ModelState.AddModelError("MatKhau", "Mật khẩu mới phải có ít nhất 6 ký tự.");

                // Kiểm tra xác nhận mật khẩu mới.
                if (string.IsNullOrEmpty(xacNhanMatKhau))
                    ModelState.AddModelError("xacNhanMatKhau", "Vui lòng nhập lại mật khẩu mới.");
                else if (!string.IsNullOrEmpty(matKhauMoi) && matKhauMoi != xacNhanMatKhau)
                    ModelState.AddModelError("xacNhanMatKhau", "Xác nhận mật khẩu không khớp.");

                // Xác thực mật khẩu hiện tại với Database.
                if (ModelState.IsValid)
                {
                    var ketQua = _passwordHasher.VerifyHashedPassword(nhanVien, nhanVien.MatKhau ?? "", matKhauHienTai!);

                    if (ketQua == PasswordVerificationResult.Failed)
                        ModelState.AddModelError("matKhauHienTai", "Mật khẩu hiện tại không đúng.");
                    else if (matKhauHienTai == matKhauMoi)
                        ModelState.AddModelError("MatKhau", "Mật khẩu mới phải khác mật khẩu hiện tại.");
                }
            }

            // 4.2.6. Lưu thông tin tài khoản.
            if (ModelState.IsValid)
            {
                nhanVien.SoDT = string.IsNullOrEmpty(soDT) ? null : soDT;

                // Mã hóa mật khẩu mới trước khi lưu.
                if (doiMatKhau)
                {
                    nhanVien.MatKhau = _passwordHasher.HashPassword(nhanVien, matKhauMoi!);
                }

                await _context.SaveChangesAsync();

                // Thông báo cập nhật thành công.
                TempData["ThongBao"] = doiMatKhau
                    ? "Cập nhật thông tin và đổi mật khẩu thành công."
                    : "Cập nhật thông tin thành công.";

                return RedirectToAction(nameof(Profile));
            }

            // 4.2.7. Khôi phục dữ liệu giao diện khi validation thất bại.
            ViewBag.SoDTGoc = nhanVien.SoDT;
            nhanVien.SoDT = input.SoDT;
            return View(nhanVien);
        }

        // ==========================================================
        // 5. ĐĂNG XUẤT
        // ==========================================================
        public IActionResult Logout()
        {
            // Xóa toàn bộ thông tin đăng nhập và phân quyền trong Session.
            HttpContext.Session.Clear();

            // Quay về trang đăng nhập Back Office.
            return RedirectToAction("Login", "Account");
        }
    }
}