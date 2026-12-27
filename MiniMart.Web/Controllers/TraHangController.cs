using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;
using Npgsql;

namespace MiniMart.Web.Controllers
{
    public class TraHangController(MiniMartDbContext context) : Controller
    {
        private readonly MiniMartDbContext _context = context;

        // ======================================================
        // 1. KIỂM TRA PHÂN QUYỀN
        // ======================================================
        private bool CoQuyen(string maPQ)
        {
            return PermissionHelper.HasPermission(HttpContext, maPQ);
        }

        // ======================================================
        // 2. CHẶN TRUY CẬP TRỰC TIẾP KHÔNG CÓ QUYỀN
        // ======================================================
        private RedirectToActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString("ShowDirectLinkError", "true");

            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            return RedirectToAction("Profile", "Account");
        }

        // ======================================================
        // 3. XÁC ĐỊNH PHẠM VI SIÊU THỊ CỦA NHÂN VIÊN
        // ======================================================
        private string? LayMaSTCuaToi()
        {
            var maST = HttpContext.Session.GetString("MaST");

            // Không có thông tin siêu thị trong Session.
            if (string.IsNullOrWhiteSpace(maST))
                return string.Empty;

            // Nhân viên được truy cập tất cả siêu thị.
            if (maST.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
                return null;

            // Nhân viên chỉ được truy cập siêu thị được phân công.
            return maST.Trim();
        }

        // ======================================================
        // 4. XỬ LÝ KHO DỮ LIỆU CHƯA SẴN SÀNG
        // ======================================================
        private ViewResult KhoDuLieuChuaSanSang()
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

            return View("KhoDuLieuChuaSanSang");
        }

        // ======================================================
        // 5. TRUY VẤN PHIẾU TRẢ HÀNG THEO PHẠM VI SIÊU THỊ
        // ======================================================
        private IQueryable<TraHang> TraHangTrongPhamVi(string? maST)
        {
            var query = _context.TraHangs
                .AsNoTracking()

                // Hóa đơn gốc và khách hàng.
                .Include(th => th.HoaDonNavigation)
                    .ThenInclude(hd => hd!.KhachHangNavigation)

                // Ca bán hàng thực hiện trả hàng và siêu thị.
                .Include(th => th.CaBanHangNavigation)
                    .ThenInclude(ca => ca!.SieuThi)

                // Nhân viên thực hiện trả hàng.
                .Include(th => th.NhanVien)
                .AsQueryable();

            // Chỉ lấy phiếu trả hàng thuộc siêu thị được phân quyền.
            if (maST != null)
                query = query.Where(th => th.CaBanHangNavigation!.MaST == maST);

            return query;
        }

        // ======================================================
        // 6. DANH SÁCH PHIẾU TRẢ HÀNG
        // ======================================================
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // 6.1. Kiểm tra quyền truy cập.
            if (!CoQuyen("WEB_BH_TRAHANG"))
                return ChanDirectLink();

            // 6.2. Xác định phạm vi siêu thị.
            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
                return ChanDirectLink();

            var cancellationToken = HttpContext.RequestAborted;

            // 6.3. Lấy danh sách siêu thị phục vụ bộ lọc.
            var sieuThiQuery = _context.SieuThis
                .AsNoTracking()
                .AsQueryable();

            if (maSTCuaToi != null)
                sieuThiQuery = sieuThiQuery.Where(st => st.MaST == maSTCuaToi);

            var dsSieuThi = await sieuThiQuery
                .OrderBy(st => st.TenST)
                .ThenBy(st => st.MaST)
                .ToListAsync(cancellationToken);

            ViewBag.DanhSachSieuThi = dsSieuThi;
            ViewBag.GioiHanSieuThi = maSTCuaToi != null;
            ViewBag.SelectedMaST = maSTCuaToi;

            // 6.4. Kiểm tra quyền xem chi tiết và in phiếu trả hàng.
            ViewBag.XemTraHang = CoQuyen("WEB_BH_TH_XEM");
            ViewBag.InTraHang = CoQuyen("WEB_BH_TH_IN");

            // 6.5. Lấy danh sách phiếu trả hàng.
            try
            {
                var dsTraHang = await TraHangTrongPhamVi(maSTCuaToi)
                    .OrderByDescending(th => th.NgayTra.HasValue)
                    .ThenByDescending(th => th.NgayTra)
                    .ThenBy(th => th.MaTH)
                    .ToListAsync(cancellationToken);

                ViewData["KhoDuLieuChuaSanSang"] = false;

                // 6.6. Trả dữ liệu về View.
                return View(dsTraHang);
            }
            catch (PostgresException ex)
                when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                // Kho dữ liệu trả hàng chưa được triển khai.
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

                ViewData["KhoDuLieuChuaSanSang"] = true;

                return View(Array.Empty<TraHang>());
            }
        }

        // ======================================================
        // 7. XEM CHI TIẾT PHIẾU TRẢ HÀNG
        // ======================================================
        [HttpGet]
        public Task<IActionResult> Details(string? id)
        {
            return LayChiTietTraHang(id, false);
        }

        private async Task<IActionResult> LayChiTietTraHang(string? id, bool inTraHang)
        {
            // 7.1. Kiểm tra quyền truy cập và xem chi tiết.
            if (!CoQuyen("WEB_BH_TRAHANG") || !CoQuyen("WEB_BH_TH_XEM"))
                return ChanDirectLink();

            // 7.2. Kiểm tra mã phiếu trả hàng.
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            id = id.Trim();

            if (id.Length > 20)
                return NotFound();

            // 7.3. Xác định phạm vi siêu thị.
            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
                return ChanDirectLink();

            var cancellationToken = HttpContext.RequestAborted;

            try
            {
                // 7.4. Lấy thông tin phiếu trả hàng.
                var traHang = await TraHangTrongPhamVi(maSTCuaToi)
                    .SingleOrDefaultAsync(th => th.MaTH == id, cancellationToken);

                // Không tìm thấy phiếu trả hàng hoặc nằm ngoài phạm vi siêu thị.
                if (traHang == null)
                    return NotFound();

                // Lấy tên quầy POS theo siêu thị và mã POS.
                var ca = traHang.CaBanHangNavigation;
                string tenPOS = ca?.MaPOS ?? "---";
                if (ca != null)
                {
                    var pos = await _context.Set<POS>().AsNoTracking()
                        .FirstOrDefaultAsync(p => p.MaST == ca.MaST && p.MaPOS == ca.MaPOS, cancellationToken);
                    tenPOS = pos?.TenPOS ?? tenPOS;
                }
                ViewBag.TenPOS = tenPOS;

                // 7.5. Lấy danh sách chi tiết trả hàng.
                var dsChiTietTraHang = await _context.ChiTietTraHangs
                    .AsNoTracking()
                    .Include(ct => ct.SanPhamNavigation)
                    .Where(ct => ct.MaTH == traHang.MaTH)
                    .OrderBy(ct => ct.MaSP)
                    .ToListAsync(cancellationToken);

                ViewBag.DanhSachChiTietTraHang = dsChiTietTraHang;

                // 7.6. Kiểm tra quyền xem hóa đơn gốc.
                bool xemDonHang = false;

                if (!string.IsNullOrWhiteSpace(traHang.MaHD)
                    && CoQuyen("WEB_BH_DONHANG")
                    && CoQuyen("WEB_BH_DH_XEM"))
                {
                    var hoaDonQuery = _context.HoaDons
                        .AsNoTracking()
                        .Where(hd => hd.MaHD == traHang.MaHD);

                    // Kiểm tra phạm vi siêu thị của hóa đơn gốc.
                    if (maSTCuaToi != null)
                        hoaDonQuery = hoaDonQuery.Where(hd => hd.CaBanHangNavigation!.MaST == maSTCuaToi);

                    xemDonHang = await hoaDonQuery.AnyAsync(cancellationToken);
                }

                ViewBag.XemDonHang = xemDonHang;

                // 7.7. Kiểm tra quyền xem ca bán hàng.
                bool xemCaBanHang = false;

                if (!string.IsNullOrWhiteSpace(traHang.MaCa)
                    && CoQuyen("WEB_BH_CA")
                    && CoQuyen("WEB_BH_CA_XEM"))
                {
                    var caBanHangQuery = _context.CaBanHangs
                        .AsNoTracking()
                        .Where(ca => ca.MaCa == traHang.MaCa);

                    // Kiểm tra phạm vi siêu thị của ca bán hàng.
                    if (maSTCuaToi != null)
                        caBanHangQuery = caBanHangQuery.Where(ca => ca.MaST == maSTCuaToi);

                    xemCaBanHang = await caBanHangQuery.AnyAsync(cancellationToken);
                }

                ViewBag.XemCaBanHang = xemCaBanHang;

                // 7.8. Kiểm tra quyền in phiếu trả hàng.
                ViewBag.XemTraHang = true;
                ViewBag.InTraHang = CoQuyen("WEB_BH_TH_IN");

                // 7.9. Truyền thông tin phạm vi siêu thị.
                ViewBag.GioiHanSieuThi = maSTCuaToi != null;
                ViewBag.SelectedMaST = maSTCuaToi;

                // 7.10. Trả dữ liệu về View Details.
                return View(inTraHang ? "Print" : "Details", traHang);
            }
            catch (PostgresException ex)
                when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                return KhoDuLieuChuaSanSang();
            }
        }

        // ======================================================
        // 8. TƯƠNG THÍCH VỚI LIÊN KẾT EDIT CŨ
        // ======================================================
        [HttpGet]
        public IActionResult Edit(string? id)
        {
            if (!CoQuyen("WEB_BH_TRAHANG") || !CoQuyen("WEB_BH_TH_XEM"))
                return ChanDirectLink();

            return RedirectToAction(nameof(Details), new { id });
        }
        // ======================================================
        // 9. IN PHIẾU TRẢ HÀNG KHỔ A4
        // ======================================================
        [HttpGet]
        public Task<IActionResult> Print(string? id)
        {
            if (!CoQuyen("WEB_BH_TRAHANG") || !CoQuyen("WEB_BH_TH_XEM") || !CoQuyen("WEB_BH_TH_IN"))
                return Task.FromResult<IActionResult>(ChanDirectLink());

            Response.Headers["Cache-Control"] = "no-store";
            return LayChiTietTraHang(id, true);
        }
    }
}