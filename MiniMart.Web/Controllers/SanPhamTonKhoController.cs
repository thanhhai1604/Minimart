using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;

namespace MiniMart.Web.Controllers
{
    public class SanPhamTonKhoController : Controller
    {
        private readonly MiniMartDbContext _context;

        public SanPhamTonKhoController(MiniMartDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // 1. KIỂM TRA PHÂN QUYỀN
        // ==========================================
        private bool CoQuyen(string maPQ)
        {
            if (string.IsNullOrWhiteSpace(HttpContext.Session.GetString("MaNV")))
            {
                return false;
            }

            var danhSachQuyen = HttpContext.Session.GetObjectFromJson<List<string>>("UserPermissions");

            return danhSachQuyen != null
                && danhSachQuyen.Contains("WEB")
                && danhSachQuyen.Contains(maPQ);
        }

        private IActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString("ShowDirectLinkError", "true");

            if (string.IsNullOrWhiteSpace(HttpContext.Session.GetString("MaNV")))
            {
                return RedirectToAction("Login", "Account");
            }

            return RedirectToAction("Profile", "Account");
        }

        // Xác định phạm vi siêu thị của tài khoản
        private string? LayMaSTCuaToi()
        {
            var maST = HttpContext.Session.GetString("MaST");

            if (string.IsNullOrWhiteSpace(maST))
            {
                return string.Empty;
            }

            return maST.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase)
                ? null
                : maST.Trim();
        }

        // ==========================================
        // 2. INDEX: DANH SÁCH SẢN PHẨM TỒN KHO
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> Index(string? maST = null, bool khuyenMai = false)
        {
            if (!CoQuyen("WEB_HH_SANPHAMTONKHO"))
            {
                return ChanDirectLink();
            }

            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            var filterMaST = maSTCuaToi ?? (string.IsNullOrWhiteSpace(maST) ? null : maST.Trim());

            // 2.1. Phân quyền giao diện
            ViewBag.XemSanPhamTonKho = CoQuyen("WEB_HH_SPTK_XEM");
            ViewBag.DongBoSanPhamTonKho = CoQuyen("WEB_HH_SPTK_DONGBO");
            ViewBag.CapNhatSanPhamTonKho = CoQuyen("WEB_HH_SPTK_XEM") && CoQuyen("WEB_HH_SPTK_CAPNHAT");

            // 2.2. Thông tin bộ lọc
            ViewBag.GioiHanSieuThi = maSTCuaToi != null;
            ViewBag.SelectedMaST = filterMaST;
            ViewBag.ChiKhuyenMai = khuyenMai;

            // 2.3. Danh sách siêu thị theo phạm vi tài khoản
            var querySieuThi = _context.SieuThis.AsNoTracking().AsQueryable();

            if (maSTCuaToi != null)
            {
                querySieuThi = querySieuThi.Where(s => s.MaST == maSTCuaToi);
            }

            ViewBag.DanhSachSieuThi = await querySieuThi
                .OrderBy(s => s.TenST)
                .ToListAsync();

            // 2.4. Danh sách sản phẩm tồn kho
            var query = _context.SanPhamTonKhos
                .AsNoTracking()
                .Include(t => t.SieuThiNavigation)
                .Include(t => t.SanPhamNavigation)
                    .ThenInclude(sp => sp!.DanhMucNavigation)
                .AsQueryable();

            if (!string.IsNullOrEmpty(filterMaST))
            {
                query = query.Where(t => t.MaST == filterMaST);
            }

            var danhSach = await query
                .OrderBy(t => t.MaST)
                .ThenBy(t => t.MaSP)
                .ToListAsync();

            return View(danhSach);
        }

        // ==========================================
        // 3. ĐỒNG BỘ SẢN PHẨM VÀO TỒN KHO
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DongBoSanPham(string? maST = null)
        {
            if (!CoQuyen("WEB_HH_SANPHAMTONKHO") || !CoQuyen("WEB_HH_SPTK_DONGBO"))
            {
                return ChanDirectLink();
            }

            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            // Không cho phép đồng bộ sang siêu thị ngoài phạm vi
            if (maSTCuaToi != null && !string.IsNullOrWhiteSpace(maST)
                && !string.Equals(maST.Trim(), maSTCuaToi, StringComparison.OrdinalIgnoreCase))
            {
                return ChanDirectLink();
            }

            var targetMaST = maSTCuaToi ?? (string.IsNullOrWhiteSpace(maST) ? null : maST.Trim());

            // 3.1. Xác định danh sách siêu thị cần đồng bộ
            List<string> danhSachMaST;

            if (!string.IsNullOrEmpty(targetMaST))
            {
                var tonTaiST = await _context.SieuThis
                    .AsNoTracking()
                    .AnyAsync(s => s.MaST == targetMaST);

                if (!tonTaiST)
                {
                    TempData["ErrorMessage"] = $"Không tìm thấy siêu thị có mã '{targetMaST}'.";
                    return RedirectToAction(nameof(Index), new { maST = maSTCuaToi });
                }

                danhSachMaST = new List<string> { targetMaST };
            }
            else
            {
                danhSachMaST = await _context.SieuThis
                    .AsNoTracking()
                    .Select(s => s.MaST)
                    .ToListAsync();
            }

            // 3.2. Lấy danh sách sản phẩm
            var danhSachMaSP = await _context.SanPhams
                .AsNoTracking()
                .Select(sp => sp.MaSP)
                .ToListAsync();

            if (!danhSachMaST.Any() || !danhSachMaSP.Any())
            {
                TempData["ErrorMessage"] = "Chưa có dữ liệu siêu thị hoặc sản phẩm để đồng bộ.";
                return RedirectToAction(nameof(Index), new { maST = targetMaST });
            }

            // 3.3. Lấy các sản phẩm đã tồn tại trong kho
            var daTonTaiSet = (await _context.SanPhamTonKhos
                .AsNoTracking()
                .Where(t => danhSachMaST.Contains(t.MaST))
                .Select(t => new { t.MaST, t.MaSP })
                .ToListAsync())
                .Select(x => $"{x.MaST}||{x.MaSP}")
                .ToHashSet();

            // 3.4. Khởi tạo các sản phẩm chưa có trong kho
            var banGhiMoi = new List<SanPhamTonKho>();

            foreach (var stId in danhSachMaST)
            {
                foreach (var spId in danhSachMaSP)
                {
                    if (!daTonTaiSet.Contains($"{stId}||{spId}"))
                    {
                        banGhiMoi.Add(new SanPhamTonKho
                        {
                            MaST = stId,
                            MaSP = spId,
                            GiaNhap = 0.00m,
                            GiaGoc = 0.00m,
                            GiaBan = 0.00m,
                            SoLuongTon = 0,
                            TrangThaiKinhDoanh = 0
                        });
                    }
                }
            }

            // 3.5. Lưu dữ liệu đồng bộ
            if (banGhiMoi.Count > 0)
            {
                await _context.SanPhamTonKhos.AddRangeAsync(banGhiMoi);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = targetMaST != null
                    ? $"Đã đồng bộ {banGhiMoi.Count} sản phẩm từ danh mục vào tồn kho siêu thị {targetMaST}."
                    : $"Đã đồng bộ {banGhiMoi.Count} dòng sản phẩm từ danh mục vào tồn kho.";
            }
            else
            {
                TempData["SuccessMessage"] = "Tất cả sản phẩm đã được đồng bộ đầy đủ lên tồn kho.";
            }

            return RedirectToAction(nameof(Index), new { maST = targetMaST });
        }

        // ==========================================
        // 4. EDIT (GET): XEM CHI TIẾT TỒN KHO
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> Edit(string maST, string maSP)
        {
            if (!CoQuyen("WEB_HH_SANPHAMTONKHO") || !CoQuyen("WEB_HH_SPTK_XEM"))
            {
                return ChanDirectLink();
            }

            if (string.IsNullOrWhiteSpace(maST) || string.IsNullOrWhiteSpace(maSP))
            {
                return NotFound();
            }

            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            // 4.1. Kiểm tra phạm vi siêu thị
            if (maSTCuaToi != null
                && !string.Equals(maST.Trim(), maSTCuaToi, StringComparison.OrdinalIgnoreCase))
            {
                return ChanDirectLink();
            }

            var targetMaST = maSTCuaToi ?? maST.Trim();
            var targetMaSP = maSP.Trim();

            // 4.2. Lấy thông tin sản phẩm tồn kho
            var item = await _context.SanPhamTonKhos
                .AsNoTracking()
                .Include(t => t.SieuThiNavigation)
                .Include(t => t.SanPhamNavigation)
                    .ThenInclude(sp => sp!.DanhMucNavigation)
                .FirstOrDefaultAsync(t => t.MaST == targetMaST && t.MaSP == targetMaSP);

            if (item == null)
            {
                return NotFound();
            }

            // 4.3. Phân quyền cập nhật trên giao diện
            ViewBag.CapNhatSanPhamTonKho = CoQuyen("WEB_HH_SPTK_CAPNHAT");
            ViewBag.GioiHanSieuThi = maSTCuaToi != null;
            ViewBag.SelectedMaST = targetMaST;

            return View(item);
        }

        // ==========================================
        // 5. EDIT (POST): CẬP NHẬT TỒN KHO
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string maST, string maSP, SanPhamTonKho model)
        {
            if (!CoQuyen("WEB_HH_SANPHAMTONKHO")
                || !CoQuyen("WEB_HH_SPTK_XEM")
                || !CoQuyen("WEB_HH_SPTK_CAPNHAT"))
            {
                return ChanDirectLink();
            }

            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            // 5.1. Kiểm tra mã siêu thị và mã sản phẩm
            var targetMaST = string.IsNullOrWhiteSpace(model.MaST) ? maST?.Trim() : model.MaST.Trim();
            var targetMaSP = string.IsNullOrWhiteSpace(model.MaSP) ? maSP?.Trim() : model.MaSP.Trim();

            if (string.IsNullOrWhiteSpace(targetMaST) || string.IsNullOrWhiteSpace(targetMaSP))
            {
                return NotFound();
            }

            // 5.2. Kiểm tra tính nhất quán giữa route và model
            if (!string.IsNullOrWhiteSpace(maST)
                && !string.Equals(maST.Trim(), targetMaST, StringComparison.Ordinal))
            {
                return ChanDirectLink();
            }

            if (!string.IsNullOrWhiteSpace(maSP)
                && !string.Equals(maSP.Trim(), targetMaSP, StringComparison.Ordinal))
            {
                return ChanDirectLink();
            }

            // 5.3. Kiểm tra phạm vi siêu thị
            if (maSTCuaToi != null
                && !string.Equals(targetMaST, maSTCuaToi, StringComparison.OrdinalIgnoreCase))
            {
                return ChanDirectLink();
            }

            targetMaST = maSTCuaToi ?? targetMaST;

            // 5.4. Lấy bản ghi hiện tại
            var existing = await _context.SanPhamTonKhos
                .Include(t => t.SieuThiNavigation)
                .Include(t => t.SanPhamNavigation)
                    .ThenInclude(sp => sp!.DanhMucNavigation)
                .FirstOrDefaultAsync(t => t.MaST == targetMaST && t.MaSP == targetMaSP);

            if (existing == null)
            {
                return NotFound();
            }

            // 5.5. Kiểm tra dữ liệu nhập
            if (model.GiaNhap < 0)
            {
                ModelState.AddModelError(nameof(SanPhamTonKho.GiaNhap), "Giá nhập không được nhỏ hơn 0.");
            }

            if (model.GiaGoc < 0)
            {
                ModelState.AddModelError(nameof(SanPhamTonKho.GiaGoc), "Giá gốc không được nhỏ hơn 0.");
            }

            if (model.GiaBan < 0)
            {
                ModelState.AddModelError(nameof(SanPhamTonKho.GiaBan), "Giá bán không được nhỏ hơn 0.");
            }

            if (model.SoLuongTon < 0)
            {
                ModelState.AddModelError(nameof(SanPhamTonKho.SoLuongTon), "Số lượng tồn không được nhỏ hơn 0.");
            }

            // 5.6. Trả lại giao diện nếu dữ liệu không hợp lệ
            if (!ModelState.IsValid)
            {
                model.MaST = existing.MaST;
                model.MaSP = existing.MaSP;
                model.SieuThiNavigation = existing.SieuThiNavigation;
                model.SanPhamNavigation = existing.SanPhamNavigation;

                ViewBag.CapNhatSanPhamTonKho = true;
                ViewBag.GioiHanSieuThi = maSTCuaToi != null;
                ViewBag.SelectedMaST = targetMaST;

                return View(model);
            }

            // 5.7. Cập nhật các trường được phép chỉnh sửa
            existing.GiaNhap = Math.Round(model.GiaNhap, 2, MidpointRounding.AwayFromZero);
            existing.GiaGoc = Math.Round(model.GiaGoc, 2, MidpointRounding.AwayFromZero);
            existing.GiaBan = Math.Round(model.GiaBan, 2, MidpointRounding.AwayFromZero);
            existing.SoLuongTon = model.SoLuongTon;
            existing.TrangThaiKinhDoanh = model.TrangThaiKinhDoanh == 1 ? 1 : 0;

            // 5.8. Lưu dữ liệu
            try
            {
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Cập nhật tồn kho thành công!";

                return RedirectToAction(nameof(Index), new { maST = targetMaST });
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.SanPhamTonKhos.AnyAsync(e => e.MaST == targetMaST && e.MaSP == targetMaSP))
                {
                    return NotFound();
                }

                throw;
            }
        }
    }
}