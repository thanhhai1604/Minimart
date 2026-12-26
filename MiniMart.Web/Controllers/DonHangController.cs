using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;
using System.Data;

namespace MiniMart.Web.Controllers
{
    public class DonHangController(MiniMartDbContext context) : Controller
    {
        private readonly MiniMartDbContext _context = context;

        // ======================================================
        // 1. KIỂM TRA PHÂN QUYỀN
        // ======================================================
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

        // ======================================================
        // 2. CHẶN TRUY CẬP TRỰC TIẾP KHÔNG CÓ QUYỀN
        // ======================================================
        private RedirectToActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString("ShowDirectLinkError", "true");

            if (string.IsNullOrWhiteSpace(HttpContext.Session.GetString("MaNV")))
            {
                return RedirectToAction("Login", "Account");
            }

            return RedirectToAction("Profile", "Account");
        }

        // ======================================================
        // 3. XÁC ĐỊNH PHẠM VI SIÊU THỊ
        // ======================================================
        private string? LayMaSTCuaToi()
        {
            var maST = HttpContext.Session.GetString("MaST");

            if (string.IsNullOrWhiteSpace(maST))
            {
                return string.Empty;
            }

            if (maST.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return maST.Trim();
        }

        // ======================================================
        // 4. TRUY VẤN HÓA ĐƠN THEO PHẠM VI SIÊU THỊ
        // ======================================================
        private IQueryable<HoaDon> HoaDonTrongPhamVi(string? maST)
        {
            var query = _context.HoaDons
                .AsNoTracking()
                .Include(hd => hd.KhachHangNavigation)
                .Include(hd => hd.CaBanHangNavigation)
                    .ThenInclude(ca => ca!.NhanVien)
                .Include(hd => hd.CaBanHangNavigation)
                    .ThenInclude(ca => ca!.SieuThi)
                .AsQueryable();

            if (maST != null)
            {
                query = query.Where(hd => hd.CaBanHangNavigation!.MaST == maST);
            }

            return query;
        }

        // ======================================================
        // 5. DANH SÁCH ĐƠN HÀNG
        // ======================================================
        [HttpGet]
        public async Task<IActionResult> Index(string? tuKhoa = null, DateOnly? ngayLap = null)
        {
            // 5.1. Kiểm tra quyền truy cập
            if (!CoQuyen("WEB_BH_DONHANG"))
            {
                return ChanDirectLink();
            }

            // 5.2. Xác định phạm vi siêu thị
            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            var cancellationToken = HttpContext.RequestAborted;

            // 5.3. Lấy danh sách siêu thị phục vụ bộ lọc
            var sieuThiQuery = _context.SieuThis
                .AsNoTracking()
                .AsQueryable();

            if (maSTCuaToi != null)
            {
                sieuThiQuery = sieuThiQuery.Where(st => st.MaST == maSTCuaToi);
            }

            var dsSieuThi = await sieuThiQuery
                .OrderBy(st => st.TenST)
                .ThenBy(st => st.MaST)
                .ToListAsync(cancellationToken);

            ViewBag.DanhSachSieuThi = dsSieuThi;
            ViewBag.GioiHanSieuThi = maSTCuaToi != null;
            ViewBag.SelectedMaST = maSTCuaToi;

            // 5.4. Kiểm tra quyền chức năng
            ViewBag.XemDonHang = CoQuyen("WEB_BH_DH_XEM");
            ViewBag.HoanThanhDonHang = CoQuyen("WEB_BH_DH_HOANTHANH");
            ViewBag.InDonHang = CoQuyen("WEB_BH_DH_IN");
            ViewBag.HuyDonHang = CoQuyen("WEB_BH_DH_HUY");

            // 5.5. Lấy danh sách đơn hàng
            var dsHoaDon = await HoaDonTrongPhamVi(maSTCuaToi)
                .OrderByDescending(hd => hd.NgayLap.HasValue)
                .ThenByDescending(hd => hd.NgayLap)
                .ThenBy(hd => hd.MaHD)
                .ToListAsync(cancellationToken);

            // 5.6. Lưu thông tin bộ lọc ban đầu
            ViewBag.TuKhoa = tuKhoa?.Trim();
            ViewBag.NgayLap = ngayLap;

            return View(dsHoaDon);
        }

        // ======================================================
        // 6. XEM CHI TIẾT ĐƠN HÀNG
        // ======================================================
        [HttpGet]
        public Task<IActionResult> Details(string? id)
        {
            return LayChiTietDonHang(id, false);
        }

        // Dùng chung dữ liệu cho màn hình chi tiết và bản in.
        private async Task<IActionResult> LayChiTietDonHang(string? id, bool inDonHang)
        {
            // 6.1. Kiểm tra quyền xem chi tiết
            if (!CoQuyen("WEB_BH_DONHANG") || !CoQuyen("WEB_BH_DH_XEM"))
            {
                return ChanDirectLink();
            }

            // 6.2. Kiểm tra mã đơn hàng
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            id = id.Trim();

            if (id.Length > 20)
            {
                return NotFound();
            }

            // 6.3. Xác định phạm vi siêu thị
            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            var cancellationToken = HttpContext.RequestAborted;

            // 6.4. Lấy thông tin đơn hàng
            var hoaDon = await HoaDonTrongPhamVi(maSTCuaToi)
                .SingleOrDefaultAsync(hd => hd.MaHD == id, cancellationToken);

            if (hoaDon == null)
            {
                return NotFound();
            }
            // 6.5. Lấy thông tin POS bán hàng
            var caBanHang = hoaDon.CaBanHangNavigation;
            string tenPOS = caBanHang?.MaPOS ?? "---";

            if (caBanHang != null)
            {
                var pos = await _context.Set<POS>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.MaST == caBanHang.MaST
                        && p.MaPOS == caBanHang.MaPOS, cancellationToken);

                if (pos != null)
                {
                    tenPOS = pos.TenPOS;
                }
            }

            ViewBag.TenPOS = tenPOS;

            // 6.6. Lấy danh sách chi tiết đơn hàng
            var dsChiTietHoaDon = await _context.ChiTietHoaDons
                .AsNoTracking()
                .Where(ct => ct.MaHD == hoaDon.MaHD)
                .OrderBy(ct => ct.MaSP)
                .ToListAsync(cancellationToken);

            ViewBag.DanhSachChiTietHoaDon = dsChiTietHoaDon;

            // 6.7. Lấy thông tin sản phẩm và UPC
            var dsMaSP = dsChiTietHoaDon
                .Select(ct => ct.MaSP)
                .Distinct()
                .ToList();

            var dsSanPham = await _context.SanPhams
                .AsNoTracking()
                .Where(sp => dsMaSP.Contains(sp.MaSP))
                .Select(sp => new
                {
                    sp.MaSP,
                    sp.TenSP,
                    sp.UPC
                })
                .ToListAsync(cancellationToken);

            ViewBag.DanhSachSanPham = dsSanPham.ToDictionary(
                sp => sp.MaSP,
                sp => sp.TenSP
            );

            ViewBag.DanhSachUPC = dsSanPham.ToDictionary(
                sp => sp.MaSP,
                sp => sp.UPC ?? string.Empty
            );

            // 6.8. Lấy danh sách chi tiết thanh toán
            var dsChiTietThanhToan = await _context.ChiTietThanhToans
                .AsNoTracking()
                .Include(ct => ct.PTThanhToan)
                .Where(ct => ct.MaHD == hoaDon.MaHD)
                .OrderBy(ct => ct.MaPTTT)
                .ToListAsync(cancellationToken);

            ViewBag.DanhSachChiTietThanhToan = dsChiTietThanhToan;

            // 6.9. Tổng hợp số lượng trả theo từng sản phẩm của đơn hàng
            var phieuTraQuery = _context.Set<TraHang>()
                .AsNoTracking()
                .Where(th => th.MaHD == hoaDon.MaHD);

            var dsSoLuongTra = await (from ct in _context.Set<ChiTietTraHang>().AsNoTracking()
                                     join th in phieuTraQuery on ct.MaTH equals th.MaTH
                                     group ct by ct.MaSP into g
                                     select new { MaSP = g.Key, SoLuongTra = g.Sum(ct => ct.SoLuongTra) })
                .ToDictionaryAsync(ct => ct.MaSP, ct => ct.SoLuongTra, cancellationToken);

            ViewBag.DanhSachSoLuongTra = dsSoLuongTra;

            // 6.10. Tổng tiền hoàn trả của tất cả phiếu trả hàng
            decimal tongTienHoanTra = await phieuTraQuery
                .SumAsync(th => th.TongTienTra ?? 0m, cancellationToken);

            ViewBag.TongTienHoanTra = tongTienHoanTra;
            ViewBag.GiaTriDonHang = (hoaDon.TongTienThanhToan ?? 0m) - (hoaDon.TienThua ?? 0m) - tongTienHoanTra;

            // 6.11. Tổng hợp tiền thuế theo thuế suất tại thời điểm bán
            ViewBag.ChiTietThue = dsChiTietHoaDon
                .GroupBy(ct => ct.ThueSuat ?? 0m)
                .OrderBy(g => g.Key)
                .ToDictionary(g => g.Key, g => g.Sum(ct => ct.TienThue ?? 0m));

            // 6.12. Kiểm tra quyền xem ca bán hàng
            bool xemCaBanHang = false;

            if (!string.IsNullOrWhiteSpace(hoaDon.MaCa)
                && CoQuyen("WEB_BH_CA")
                && CoQuyen("WEB_BH_CA_XEM"))
            {
                var caBanHangQuery = _context.CaBanHangs
                    .AsNoTracking()
                    .Where(ca => ca.MaCa == hoaDon.MaCa);

                if (maSTCuaToi != null)
                {
                    caBanHangQuery = caBanHangQuery.Where(ca => ca.MaST == maSTCuaToi);
                }

                xemCaBanHang = await caBanHangQuery.AnyAsync(cancellationToken);
            }

            ViewBag.XemCaBanHang = xemCaBanHang;

            // 6.13. Kiểm tra quyền xem khách hàng
            ViewBag.XemKhachHang = !string.IsNullOrWhiteSpace(hoaDon.MaKH)
                && CoQuyen("WEB_KHACHHANG")
                && CoQuyen("WEB_KH_XEM");

            // 6.14. Kiểm tra quyền và trạng thái đơn hàng
            ViewBag.XemDonHang = true;

            ViewBag.HoanThanhDonHang = hoaDon.TrangThai == 0
                && CoQuyen("WEB_BH_DH_HOANTHANH");

            ViewBag.InDonHang = CoQuyen("WEB_BH_DH_IN");

            ViewBag.HuyDonHang = hoaDon.TrangThai == 0
                && CoQuyen("WEB_BH_DH_HUY");

            // 6.15. Thông tin phạm vi siêu thị
            ViewBag.GioiHanSieuThi = maSTCuaToi != null;
            ViewBag.SelectedMaST = maSTCuaToi;

            return View(inDonHang ? "Print" : "Details", hoaDon);
        }

        // ======================================================
        // 7. HOÀN THÀNH ĐƠN HÀNG COD
        // ======================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HoanThanhDonHang(string? id)
        {
            // 7.1. Kiểm tra quyền chức năng
            if (!CoQuyen("WEB_BH_DONHANG")
                || !CoQuyen("WEB_BH_DH_XEM")
                || !CoQuyen("WEB_BH_DH_HOANTHANH"))
            {
                return ChanDirectLink();
            }

            if (string.IsNullOrWhiteSpace(id) || id.Trim().Length > 20)
            {
                return NotFound();
            }

            id = id.Trim();

            // 7.2. Kiểm tra phạm vi siêu thị
            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            var cancellationToken = HttpContext.RequestAborted;

            // 7.3. Khởi tạo Transaction
            await using var transaction = await _context.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            try
            {
                var query = _context.HoaDons
                    .Include(hd => hd.CaBanHangNavigation)
                    .Where(hd => hd.MaHD == id);

                if (maSTCuaToi != null)
                {
                    query = query.Where(hd => hd.CaBanHangNavigation!.MaST == maSTCuaToi);
                }

                var hoaDon = await query.SingleOrDefaultAsync(cancellationToken);

                if (hoaDon == null)
                {
                    return NotFound();
                }

                // 7.4. Chỉ cho phép hoàn thành đơn chưa thanh toán
                if (hoaDon.TrangThai != 0)
                {
                    TempData["ErrorMessage"] = "Chỉ được hoàn thành đơn hàng chưa thanh toán.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (hoaDon.CaBanHangNavigation == null)
                {
                    TempData["ErrorMessage"] = "Không tìm thấy ca bán hàng của đơn hàng.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (!hoaDon.TongTien.HasValue || hoaDon.TongTien.Value < 0)
                {
                    TempData["ErrorMessage"] = "Tổng tiền đơn hàng không hợp lệ.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                decimal tongTien = hoaDon.TongTien.Value;

                // 7.5. Kiểm tra thông tin chi tiết thanh toán
                var dsThanhToan = await _context.ChiTietThanhToans
                    .Where(ct => ct.MaHD == hoaDon.MaHD)
                    .ToListAsync(cancellationToken);

                decimal tongChiTietThanhToan = dsThanhToan.Sum(ct => ct.SoTienThanhToan);

                decimal tienMat = dsThanhToan.Where(ct => ct.MaPTTT == "TIENMAT")
                    .Sum(ct => ct.SoTienThanhToan);
                decimal tienThua = tongChiTietThanhToan - tongTien;
                if (!dsThanhToan.Any(ct => ct.MaPTTT == "COD" && ct.SoTienThanhToan > 0)
                    || dsThanhToan.Any(ct => ct.SoTienThanhToan <= 0)
                    || tienThua < 0 || tienThua > tienMat)
                {
                    TempData["ErrorMessage"] = "Thông tin thanh toán COD chưa đầy đủ hoặc không khớp với tổng tiền đơn hàng.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                // 7.6. Cập nhật trạng thái và thời gian hoàn thành
                hoaDon.TrangThai = 1;
                hoaDon.NgayHoanThanh = DateTime.SpecifyKind(DateTime.UtcNow.AddHours(7), DateTimeKind.Unspecified);
                hoaDon.TongTienThanhToan = tongChiTietThanhToan;
                hoaDon.TienThua = tienThua;
                var sanPhamDaGiao = await _context.ChiTietHoaDons
                    .Where(ct => ct.MaHD == hoaDon.MaHD && ct.TrangThai == 0)
                    .ToListAsync(cancellationToken);
                foreach (var ct in sanPhamDaGiao) ct.TrangThai = 1;
                // PostgreSQL đối soát điểm khi HOADON chuyển trạng thái.

                // 7.7. Ghi nhận doanh thu vào ca bán hàng gốc (kể cả ca đã đóng)
                hoaDon.CaBanHangNavigation.TongTienBan += tongTien;

                // Đơn COD đã trừ tồn kho khi tạo đơn.
                // Không trừ tồn kho thêm khi hoàn thành.

                // 7.8. Lưu dữ liệu
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                TempData["SuccessMessage"] = $"Hoàn thành đơn hàng '{hoaDon.MaHD}' thành công!";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                TempData["ErrorMessage"] = "Không thể hoàn thành đơn hàng. Vui lòng tải lại dữ liệu và thử lại.";
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // ======================================================
        // 8. HỦY ĐƠN HÀNG COD
        // ======================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HuyDonHang(string? id)
        {
            // 8.1. Kiểm tra quyền chức năng
            if (!CoQuyen("WEB_BH_DONHANG")
                || !CoQuyen("WEB_BH_DH_XEM")
                || !CoQuyen("WEB_BH_DH_HUY"))
            {
                return ChanDirectLink();
            }

            if (string.IsNullOrWhiteSpace(id) || id.Trim().Length > 20)
            {
                return NotFound();
            }

            id = id.Trim();

            // 8.2. Kiểm tra phạm vi siêu thị
            var maSTCuaToi = LayMaSTCuaToi();

            if (maSTCuaToi == string.Empty)
            {
                return ChanDirectLink();
            }

            var cancellationToken = HttpContext.RequestAborted;

            // 8.3. Khởi tạo Transaction
            await using var transaction = await _context.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            try
            {
                var query = _context.HoaDons
                    .Include(hd => hd.CaBanHangNavigation)
                    .Where(hd => hd.MaHD == id);

                if (maSTCuaToi != null)
                {
                    query = query.Where(hd => hd.CaBanHangNavigation!.MaST == maSTCuaToi);
                }

                var hoaDon = await query.SingleOrDefaultAsync(cancellationToken);

                if (hoaDon == null)
                {
                    return NotFound();
                }

                // 8.4. Chỉ cho phép hủy đơn chưa thanh toán
                if (hoaDon.TrangThai != 0)
                {
                    TempData["ErrorMessage"] = "Chỉ được hủy đơn hàng chưa thanh toán.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (hoaDon.CaBanHangNavigation == null)
                {
                    TempData["ErrorMessage"] = "Không xác định được siêu thị của đơn hàng.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if ((hoaDon.TongTienThanhToan ?? 0) > 0)
                {
                    TempData["ErrorMessage"] = "Đơn hàng đã ghi nhận tiền thanh toán nên không thể hủy trực tiếp.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                string maST = hoaDon.CaBanHangNavigation.MaST;

                // 8.5. Lấy danh sách sản phẩm của đơn hàng
                var dsChiTietHoaDon = await _context.ChiTietHoaDons
                    .AsNoTracking()
                    .Where(ct => ct.MaHD == hoaDon.MaHD)
                    .ToListAsync(cancellationToken);

                if (dsChiTietHoaDon.Count == 0)
                {
                    TempData["ErrorMessage"] = "Đơn hàng không có chi tiết sản phẩm để hoàn tồn kho.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                // 8.6. Tổng hợp số lượng cần hoàn theo sản phẩm
                var dsHoanTonKho = dsChiTietHoaDon
                    .GroupBy(ct => ct.MaSP)
                    .Select(g => new
                    {
                        MaSP = g.Key,
                        SoLuong = g.Sum(ct => ct.SoLuong)
                    })
                    .ToList();

                if (dsHoanTonKho.Any(ct => ct.SoLuong <= 0))
                {
                    TempData["ErrorMessage"] = "Số lượng sản phẩm trong đơn hàng không hợp lệ.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                var dsMaSP = dsHoanTonKho
                    .Select(ct => ct.MaSP)
                    .ToList();

                // 8.7. Lấy tồn kho đúng siêu thị
                var dsTonKho = await _context.SanPhamTonKhos
                    .Where(tk => tk.MaST == maST && dsMaSP.Contains(tk.MaSP))
                    .ToListAsync(cancellationToken);

                var tonKhoTheoMaSP = dsTonKho.ToDictionary(tk => tk.MaSP);

                // Kiểm tra đầy đủ dữ liệu trước khi cập nhật
                foreach (var ct in dsHoanTonKho)
                {
                    if (!tonKhoTheoMaSP.ContainsKey(ct.MaSP))
                    {
                        TempData["ErrorMessage"] = $"Không tìm thấy tồn kho sản phẩm '{ct.MaSP}' tại siêu thị '{maST}'.";
                        return RedirectToAction(nameof(Details), new { id });
                    }
                }

                // 8.8. Hoàn lại số lượng tồn kho
                foreach (var ct in dsHoanTonKho)
                {
                    var tonKho = tonKhoTheoMaSP[ct.MaSP];

                    tonKho.SoLuongTon = checked(tonKho.SoLuongTon + ct.SoLuong);
                }

                // 8.9. Chuyển trạng thái sang Đã hủy
                hoaDon.TrangThai = 4;
                hoaDon.NgayHoanThanh = null;
                hoaDon.TongTienThanhToan = 0;
                hoaDon.TienThua = 0;

                // Không xóa HOADON.
                // Không xóa CHITIETHOADON.
                // Không xóa CHITIETTHANHTOAN.
                // Không ghi nhận doanh thu.

                // 8.10. Lưu dữ liệu
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                TempData["SuccessMessage"] = $"Hủy đơn hàng '{hoaDon.MaHD}' và hoàn lại tồn kho thành công!";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                TempData["ErrorMessage"] = "Không thể hủy đơn hàng. Vui lòng tải lại dữ liệu và thử lại.";
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // ======================================================
        // 9. IN ĐƠN HÀNG KHỔ A4
        // ======================================================
        [HttpGet]
        public Task<IActionResult> Print(string? id)
        {
            // Kiểm tra quyền in trước khi truy vấn dữ liệu.
            if (!CoQuyen("WEB_BH_DONHANG") || !CoQuyen("WEB_BH_DH_XEM") || !CoQuyen("WEB_BH_DH_IN"))
            {
                return Task.FromResult<IActionResult>(ChanDirectLink());
            }

            // Không lưu bản in chứa thông tin khách hàng vào bộ nhớ đệm.
            Response.Headers["Cache-Control"] = "no-store";

            // Dùng chung kiểm tra mã đơn, phạm vi siêu thị và dữ liệu chi tiết.
            return LayChiTietDonHang(id, true);
        }
    }
}