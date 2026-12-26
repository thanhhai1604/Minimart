using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;

namespace MiniMart.Web.Controllers
{
    public class KhachHangController : Controller
    {
        // Đổi mã khách hàng vãng lai mặc định tại duy nhất dòng này
        private const string MaKhachHangVangLai = "KHVLMINIMART";

        private readonly MiniMartDbContext _context;

        public KhachHangController(MiniMartDbContext context)
        {
            _context = context;
        }

        private bool CoQuyen(string maPQ) =>
            PermissionHelper.HasPermission(HttpContext, maPQ);

        private bool LaKhachHangVangLai(string? maKH) =>
            !string.IsNullOrWhiteSpace(maKH) &&
            string.Equals(
                maKH.Trim(),
                MaKhachHangVangLai,
                StringComparison.OrdinalIgnoreCase);

        private IActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString(
                "ShowDirectLinkError", "true");

            return RedirectToAction("Profile", "Account");
        }


        // ======================================================
        // 1. INDEX - DANH SÁCH KHÁCH HÀNG
        // ======================================================

        public async Task<IActionResult> Index()
        {
            if (!CoQuyen("WEB_KHACHHANG") &&
                !CoQuyen("WEB_KH_XEM"))
            {
                return ChanDirectLink();
            }

            var danhSachKH = await _context.KhachHangs
                .AsNoTracking()
                .OrderBy(k => k.MaKH)
                .ToListAsync();

            return View(danhSachKH);
        }


        // ======================================================
        // 2. CREATE - THÊM KHÁCH HÀNG
        // ======================================================

        // CREATE (GET)
        [HttpGet]
        public IActionResult Create()
        {
            if (!CoQuyen("WEB_KH_THEM"))
            {
                return ChanDirectLink();
            }

            return View();
        }


        // CREATE (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(KhachHang kh)
        {
            if (!CoQuyen("WEB_KH_THEM"))
            {
                return ChanDirectLink();
            }

            // Kiểm tra mã khách hàng đã tồn tại
            if (await _context.KhachHangs
                .AnyAsync(k => k.MaKH == kh.MaKH))
            {
                ModelState.AddModelError(
                    "MaKH",
                    "Mã khách hàng này đã tồn tại trong hệ thống.");
            }

            // Khi tạo mới, các điểm mặc định là 0
            kh.DiemTichLuy = 0;
            kh.DiemSuDung = 0;
            kh.DiemKhaDung = 0;

            if (ModelState.IsValid)
            {
                _context.Add(kh);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Thêm mới khách hàng thành công!";

                return RedirectToAction(nameof(Index));
            }

            return View(kh);
        }


        // ======================================================
        // 3. EDIT - CHỈNH SỬA KHÁCH HÀNG
        // ======================================================

        // EDIT (GET)
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (!CoQuyen("WEB_KH_XEM") &&
                !CoQuyen("WEB_KH_SUA"))
            {
                return ChanDirectLink();
            }

            if (string.IsNullOrEmpty(id))
                return NotFound();

            var kh = await _context.KhachHangs.FindAsync(id);

            if (kh == null)
                return NotFound();

            // Kiểm tra khách hàng vãng lai mặc định
            ViewBag.LaKhachVangLai =
                LaKhachHangVangLai(kh.MaKH);

            // Nạp danh sách hóa đơn của khách hàng.
            // Truy xuất thông tin siêu thị thông qua ca bán hàng.
            // HOADON -> CABANHANG -> SIEUTHI
            ViewBag.DanhSachHoaDon = await _context.HoaDons
                .Where(h => h.MaKH == id)
                .Include(h => h.CaBanHangNavigation)
                .ThenInclude(ca => ca!.SieuThi)
                .OrderByDescending(h => h.NgayLap)
                .ToListAsync();

            return View(kh);
        }


        // EDIT (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            KhachHang kh)
        {
            if (!CoQuyen("WEB_KH_SUA"))
            {
                return ChanDirectLink();
            }

            if (id != kh.MaKH)
                return NotFound();

            var khGoc = await _context.KhachHangs.FindAsync(id);

            if (khGoc == null)
                return NotFound();

            // Kiểm tra khách hàng vãng lai mặc định
            bool laKhachVangLai =
                LaKhachHangVangLai(khGoc.MaKH);

            ViewBag.LaKhachVangLai = laKhachVangLai;

            // Không cho phép thay đổi tên khách hàng vãng lai
            if (laKhachVangLai)
            {
                kh.TenKH = khGoc.TenKH;

                ModelState.Remove(nameof(KhachHang.TenKH));
            }

            // Giữ nguyên điểm tích lũy và điểm sử dụng cũ.
            // Không cho phép client ghi đè trực tiếp các điểm
            // nếu không thông qua logic nghiệp vụ.
            kh.DiemTichLuy = khGoc.DiemTichLuy;
            kh.DiemSuDung = khGoc.DiemSuDung;

            // Tự động tính lại điểm khả dụng
            kh.DiemKhaDung =
                khGoc.DiemTichLuy - khGoc.DiemSuDung;

            ModelState.Remove(nameof(KhachHang.DiemTichLuy));
            ModelState.Remove(nameof(KhachHang.DiemSuDung));
            ModelState.Remove(nameof(KhachHang.DiemKhaDung));

            if (ModelState.IsValid)
            {
                try
                {
                    // Chỉ cập nhật tên nếu không phải
                    // khách hàng vãng lai mặc định
                    if (!laKhachVangLai)
                    {
                        khGoc.TenKH = kh.TenKH;
                    }

                    khGoc.SoDT = kh.SoDT;
                    khGoc.Email = kh.Email;
                    khGoc.DiaChi = kh.DiaChi;

                    _context.Update(khGoc);

                    await _context.SaveChangesAsync();

                    TempData["SuccessMessage"] =
                        "Cập nhật thông tin khách hàng thành công!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.KhachHangs
                        .Any(e => e.MaKH == kh.MaKH))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }

                return RedirectToAction(nameof(Index));
            }

            if (laKhachVangLai)
            {
                kh.TenKH = khGoc.TenKH;
            }

            // Nạp lại danh sách hóa đơn nếu dữ liệu
            // cập nhật không hợp lệ.
            // HOADON -> CABANHANG -> SIEUTHI
            ViewBag.DanhSachHoaDon = await _context.HoaDons
                .Where(h => h.MaKH == id)
                .Include(h => h.CaBanHangNavigation)
                .ThenInclude(ca => ca!.SieuThi)
                .OrderByDescending(h => h.NgayLap)
                .ToListAsync();

            return View(kh);
        }


        // ======================================================
        // 4. DELETE - XÓA KHÁCH HÀNG
        // ======================================================

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!CoQuyen("WEB_KH_XOA"))
            {
                return ChanDirectLink();
            }

            var kh = await _context.KhachHangs.FindAsync(id);

            if (kh != null)
            {
                // Không cho phép xóa khách hàng vãng lai
                // mặc định của hệ thống
                if (LaKhachHangVangLai(kh.MaKH))
                {
                    TempData["ErrorMessage"] =
                        "Không thể xóa khách hàng vãng lai mặc định của hệ thống!";

                    return RedirectToAction(nameof(Index));
                }

                // Kiểm tra khách hàng đã phát sinh hóa đơn
                bool hasHoaDon = await _context.HoaDons
                    .AnyAsync(h => h.MaKH == id);

                if (hasHoaDon)
                {
                    TempData["ErrorMessage"] =
                        "Không thể xóa khách hàng đã phát sinh hóa đơn mua hàng!";

                    return RedirectToAction(nameof(Index));
                }

                _context.KhachHangs.Remove(kh);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Xóa khách hàng thành công!";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}