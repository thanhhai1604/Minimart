using System.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;
using MiniMart.Web.Models;
namespace MiniMart.Web.Controllers
{
    public class CaBanHangController(MiniMartDbContext context) : Controller
    {
        private readonly MiniMartDbContext _context = context;
        // ==========================================================
        // 1. KIỂM TRA PHÂN QUYỀN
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
        // ==========================================================
        // 2. CHẶN TRUY CẬP TRỰC TIẾP KHÔNG CÓ QUYỀN
        // ==========================================================
        private RedirectToActionResult ChanDirectLink()
        {
            HttpContext.Session.SetString("ShowDirectLinkError", "true");
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");
            return RedirectToAction("Profile", "Account");
        }
        // ==========================================================
        // 3. XÁC ĐỊNH PHẠM VI SIÊU THỊ CỦA NHÂN VIÊN
        // ==========================================================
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
        // ==========================================================
        // 4. DANH SÁCH CA BÁN HÀNG
        // ==========================================================
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // 4.1. Kiểm tra quyền truy cập danh sách.
            if (!CoQuyen("WEB_BH_CA"))
                return ChanDirectLink();
            // 4.2. Xác định phạm vi siêu thị.
            var maSTCuaToi = LayMaSTCuaToi();
            if (maSTCuaToi == string.Empty)
                return ChanDirectLink();
            var cancellationToken = HttpContext.RequestAborted;
            // 4.3. Lấy danh sách siêu thị phục vụ bộ lọc.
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
            // 4.4. Lấy danh sách ca bán hàng.
            var caBanHangQuery = _context.CaBanHangs
                .AsNoTracking()
                .Include(ca => ca.NhanVien)
                .Include(ca => ca.SieuThi)
                .AsQueryable();
            if (maSTCuaToi != null)
                caBanHangQuery = caBanHangQuery
                    .Where(ca => ca.MaST == maSTCuaToi);
            var dsCaBanHang = await caBanHangQuery
                .OrderByDescending(ca => ca.ThoiGianMo)
                .ThenBy(ca => ca.MaCa)
                .ToListAsync(cancellationToken);
            // 4.5. Lấy danh sách POS.
            var posQuery = _context.POS
                .AsNoTracking()
                .AsQueryable();
            if (maSTCuaToi != null)
                posQuery = posQuery.Where(pos => pos.MaST == maSTCuaToi);
            var dsPOS = await posQuery
                .OrderBy(pos => pos.MaST)
                .ThenBy(pos => pos.MaPOS)
                .ToListAsync(cancellationToken);
            // Sử dụng khóa kép MaST và MaPOS để tránh trùng mã POS.
            ViewBag.DanhSachPOS = dsPOS.ToDictionary(
                pos => (pos.MaST, pos.MaPOS),
                pos => pos.TenPOS);
            // 4.6. Kiểm tra quyền xem chi tiết và đóng ca.
            ViewBag.XemCaBanHang = CoQuyen("WEB_BH_CA_XEM");
            ViewBag.DongCaBanHang = CoQuyen("WEB_BH_CA_DONG");
            // 4.7. Lấy danh sách mã ca bán hàng.
            var dsMaCa = dsCaBanHang
                .Select(ca => ca.MaCa)
                .ToList();
            // 4.8. Tổng hợp tiền đầu ca và tiền bổ sung.
            // Chỉ tính số tiền của các giao dịch còn hiệu lực.
            var dsTongHopTienDauCa = await _context.TienDauCas
                .AsNoTracking()
                .Where(tdc => dsMaCa.Contains(tdc.MaCa))
                .GroupBy(tdc => tdc.MaCa)
                .Select(g => new
                {
                    MaCa = g.Key,
                    TienDauCa = g.Where(tdc => tdc.Loai == 0
                        && tdc.TrangThai == 1)
                        .Sum(tdc => tdc.SoTien),
                    TienBoSung = g.Where(tdc => tdc.Loai == 1
                        && tdc.TrangThai == 1)
                        .Sum(tdc => tdc.SoTien),
                    TongTienCap = g.Where(tdc => tdc.TrangThai == 1)
                        .Sum(tdc => tdc.SoTien),
                    TongTienHuy = g.Where(tdc => tdc.TrangThai == 0)
                        .Sum(tdc => tdc.SoTien),
                    SoLanNhapDauCa = g.Count(tdc => tdc.Loai == 0),
                    SoLanBoSung = g.Count(tdc => tdc.Loai == 1
                        && tdc.TrangThai == 1),
                    SoLanHuy = g.Count(tdc => tdc.TrangThai == 0)
                })
                .ToListAsync(cancellationToken);
            ViewBag.DanhSachTienDauCa = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.TienDauCa);
            ViewBag.DanhSachTienBoSung = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.TienBoSung);
            ViewBag.DanhSachTongTienCap = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.TongTienCap);
            ViewBag.DanhSachSoLanNhapDauCa = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.SoLanNhapDauCa);
            ViewBag.DanhSachTongTienHuy = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.TongTienHuy);
            ViewBag.DanhSachSoLanBoSung = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.SoLanBoSung);
            ViewBag.DanhSachSoLanHuy = dsTongHopTienDauCa
                .ToDictionary(x => x.MaCa, x => x.SoLanHuy);
            // 4.9. Tổng hợp tiền trả hàng theo ca.
            ViewBag.DanhSachTongTienTra = await _context.TraHangs
                .AsNoTracking()
                .Where(th => dsMaCa.Contains(th.MaCa))
                .GroupBy(th => th.MaCa)
                .Select(g => new
                {
                    MaCa = g.Key,
                    TongTien = g.Sum(th => th.TongTienTra ?? 0m)
                })
                .ToDictionaryAsync(
                    x => x.MaCa,
                    x => x.TongTien,
                    cancellationToken);
            // 4.10. Trả dữ liệu về View.
            return View(dsCaBanHang);
        }
        // ==========================================================
        // 5. XEM CHI TIẾT CA BÁN HÀNG
        // ==========================================================
        [HttpGet]
        public async Task<IActionResult> Details(string? id)
        {
            // 5.1. Kiểm tra quyền truy cập và quyền xem chi tiết.
            if (!CoQuyen("WEB_BH_CA") || !CoQuyen("WEB_BH_CA_XEM"))
                return ChanDirectLink();
            // 5.2. Kiểm tra mã ca bán hàng.
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();
            id = id.Trim();
            if (id.Length > 50)
                return NotFound();
            // 5.3. Xác định phạm vi siêu thị.
            var maSTCuaToi = LayMaSTCuaToi();
            if (maSTCuaToi == string.Empty)
                return ChanDirectLink();
            var cancellationToken = HttpContext.RequestAborted;
            // Đảm bảo dữ liệu chi tiết được đọc từ cùng một snapshot.
            await using var transaction = await _context.Database
                .BeginTransactionAsync(
                    IsolationLevel.RepeatableRead,
                    cancellationToken);
            // 5.4. Lấy thông tin ca bán hàng.
            var caBanHangQuery = _context.CaBanHangs
                .AsNoTracking()
                .Include(ca => ca.NhanVien)
                .Include(ca => ca.SieuThi)
                .Where(ca => ca.MaCa == id);
            // Ngăn truy cập ca bán hàng của siêu thị khác.
            if (maSTCuaToi != null)
                caBanHangQuery = caBanHangQuery
                    .Where(ca => ca.MaST == maSTCuaToi);
            var caBanHang = await caBanHangQuery
                .SingleOrDefaultAsync(cancellationToken);
            if (caBanHang == null)
                return NotFound();
            // 5.5. Lấy thông tin POS của ca bán hàng.
            var pos = await _context.POS
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.MaST == caBanHang.MaST
                        && p.MaPOS == caBanHang.MaPOS,
                    cancellationToken);
            ViewBag.TenPOS = pos?.TenPOS ?? caBanHang.MaPOS;
            // 5.6. Lấy toàn bộ lịch sử tiền đầu ca và tiền bổ sung.
            // Bao gồm cả giao dịch còn hiệu lực và giao dịch đã hủy.
            var dsTienDauCa = await _context.TienDauCas
                .AsNoTracking()
                .Include(tdc => tdc.NhanVienCapTien)
                .Include(tdc => tdc.NhanVienNhanTien)
                .Include(tdc => tdc.NhanVienHuy)
                .Where(tdc => tdc.MaCa == caBanHang.MaCa)
                .OrderBy(tdc => tdc.Loai)
                .ThenBy(tdc => tdc.ThoiGian)
                .ThenBy(tdc => tdc.MaTDC)
                .ToListAsync(cancellationToken);
            // 5.7. Tính tổng tiền đầu ca và tiền bổ sung.
            // Chỉ tính các giao dịch còn hiệu lực.
            decimal tienDauCa = dsTienDauCa
                .Where(tdc => tdc.Loai == 0
                    && tdc.TrangThai == 1)
                .Sum(tdc => tdc.SoTien);
            decimal tienBoSung = dsTienDauCa
                .Where(tdc => tdc.Loai == 1
                    && tdc.TrangThai == 1)
                .Sum(tdc => tdc.SoTien);
            decimal tongTienCap = tienDauCa + tienBoSung;
            // Tổng số tiền của các giao dịch đã hủy.
            decimal tongTienHuy = dsTienDauCa
                .Where(tdc => tdc.TrangThai == 0)
                .Sum(tdc => tdc.SoTien);
            // Số lần bổ sung tiền còn hiệu lực.
            int soLanBoSung = dsTienDauCa
                .Count(tdc => tdc.Loai == 1
                    && tdc.TrangThai == 1);
            // Số lần hủy giao dịch cấp tiền.
            int soLanHuy = dsTienDauCa
                .Count(tdc => tdc.TrangThai == 0);
            // 5.8. Kiểm tra tính hợp lệ của dữ liệu cấp tiền.
            string? loiTienDauCa = KiemTraDuLieuTienDauCa(
                caBanHang,
                dsTienDauCa);
            ViewBag.DanhSachTienDauCa = dsTienDauCa;
            ViewBag.TienDauCa = tienDauCa;
            ViewBag.TienBoSung = tienBoSung;
            ViewBag.TongTienCap = tongTienCap;
            ViewBag.TongTienHuy = tongTienHuy;
            ViewBag.SoLanBoSung = soLanBoSung;
            ViewBag.SoLanHuy = soLanHuy;
            ViewBag.LoiTienDauCa = loiTienDauCa;
            // 5.9. Lấy danh sách hóa đơn thuộc ca bán hàng.
            var hoaDonQuery = _context.HoaDons
                .AsNoTracking()
                .Include(hd => hd.KhachHangNavigation)
                .Where(hd => hd.MaCa == caBanHang.MaCa);
            if (maSTCuaToi != null)
                hoaDonQuery = hoaDonQuery
                    .Where(hd => hd.CaBanHangNavigation!.MaST == maSTCuaToi);
            var dsHoaDon = await hoaDonQuery
                .OrderByDescending(hd => hd.NgayLap)
                .ThenBy(hd => hd.MaHD)
                .ToListAsync(cancellationToken);
            ViewBag.DanhSachHoaDon = dsHoaDon;
            ViewBag.TongSoDonHang = dsHoaDon.Count;
            // 5.10. Lấy danh sách mã hóa đơn.
            var dsMaHD = dsHoaDon
                .Select(hd => hd.MaHD)
                .ToList();
            // 5.11. Tính tổng tiền hoàn trả theo từng đơn hàng.
            // Bao gồm cả các lần trả hàng phát sinh ở ca khác.
            var dsTienHoanTra = await _context.TraHangs
                .AsNoTracking()
                .Where(th => dsMaHD.Contains(th.MaHD))
                .GroupBy(th => th.MaHD)
                .Select(g => new
                {
                    MaHD = g.Key,
                    TongTienHoanTra = g.Sum(th => th.TongTienTra ?? 0m)
                })
                .ToDictionaryAsync(
                    x => x.MaHD,
                    x => x.TongTienHoanTra,
                    cancellationToken);
            ViewBag.DanhSachTienHoanTra = dsTienHoanTra;
            // 5.12. Lấy danh sách đơn hàng đã thanh toán.
            // 1: Hoàn thành.
            // 2: Đã trả một phần.
            // 3: Đã trả toàn bộ.
            // Không tính đơn chưa thanh toán và đơn đã hủy.
            var dsHoaDonDaThanhToan = dsHoaDon
                .Where(hd => hd.TrangThai == 1
                    || hd.TrangThai == 2
                    || hd.TrangThai == 3)
                .ToList();
            var dsMaHDDaThanhToan = dsHoaDonDaThanhToan
                .Select(hd => hd.MaHD)
                .ToList();
            // 5.13. Tính tổng tiền thanh toán và tiền thừa.
            decimal tongTienThanhToan = dsHoaDonDaThanhToan
                .Sum(hd => hd.TongTienThanhToan ?? 0m);
            decimal tongTienThua = dsHoaDonDaThanhToan
                .Sum(hd => hd.TienThua ?? 0m);
            // 5.14. Tính tiền trả hàng phát sinh trong ca hiện tại.
            // Bao gồm cả trả hàng của đơn hàng thuộc ca trước.
            decimal tienTraHang = await _context.TraHangs
                .AsNoTracking()
                .Where(th => th.MaCa == caBanHang.MaCa)
                .SumAsync(
                    th => th.TongTienTra ?? 0m,
                    cancellationToken);
            // 5.15. Lấy chi tiết thanh toán theo phương thức.
            var dsThanhToan = await _context.ChiTietThanhToans
                .AsNoTracking()
                .Where(ct => dsMaHDDaThanhToan.Contains(ct.MaHD))
                .GroupBy(ct => new { ct.MaHD, ct.MaPTTT })
                .Select(g => new
                {
                    g.Key.MaHD,
                    g.Key.MaPTTT,
                    TongTien = g.Sum(ct => ct.SoTienThanhToan)
                })
                .ToListAsync(cancellationToken);
            // 5.16. Tính tổng tiền theo từng phương thức thanh toán.
            decimal tienThanhToanTienMat = 0m;
            decimal tienThanhToanChuyenKhoan = 0m;
            decimal tienThanhToanMomo = 0m;
            decimal tienThanhToanCOD = 0m;
            decimal tienThanhToanKhac = 0m;
            foreach (var thanhToan in dsThanhToan)
            {
                switch (thanhToan.MaPTTT?.Trim().ToUpperInvariant())
                {
                    case "TIENMAT":
                        tienThanhToanTienMat += thanhToan.TongTien;
                        break;
                    case "CHUYENKHOAN":
                        tienThanhToanChuyenKhoan += thanhToan.TongTien;
                        break;
                    case "MOMO":
                        tienThanhToanMomo += thanhToan.TongTien;
                        break;
                    case "COD":
                        tienThanhToanCOD += thanhToan.TongTien;
                        break;
                    case "DIEMTHUONG":
                        // Điểm thưởng là giảm giá, không phải tiền thực thu.
                        break;
                    default:
                        tienThanhToanKhac += thanhToan.TongTien;
                        break;
                }
            }
            // 5.17. Tính tiền thanh toán Online.
            // Online = Chuyển khoản + MoMo.
            decimal tienThanhToanOnline =
                tienThanhToanChuyenKhoan + tienThanhToanMomo;
            // 5.18. Tính tiền mặt hiện có trong ca.
            // Bao gồm tiền đầu ca và tiền bổ sung còn hiệu lực.
            // Không tính các giao dịch cấp tiền đã hủy.
            // COD đã thanh toán được tính vào tiền mặt.
            // Tiền thừa và tiền hoàn trả được chi bằng tiền mặt.
            decimal tienMat = tongTienCap
                + tienThanhToanTienMat
                + tienThanhToanCOD
                - tongTienThua
                - tienTraHang;
            // 5.19. Tính tiền bán hàng thực thu.
            // Không bao gồm điểm thưởng và tiền được cấp.
            decimal tienBanHang = tienThanhToanTienMat
                + tienThanhToanCOD
                + tienThanhToanOnline
                + tienThanhToanKhac
                - tongTienThua;
            // 5.20. Tính tiền cuối ca.
            // Tiền cuối ca = Tổng tiền được cấp còn hiệu lực
            //              + Tiền bán hàng
            //              - Tiền trả hàng.
            // Không trừ tiền đã hủy thêm lần nữa.
            decimal tienCuoiCa = tongTienCap
                + tienBanHang
                - tienTraHang;
            // 5.21. Kiểm tra số dư tiền trong ca.
            // Không tự động chuyển số dư âm về 0.
            // Giữ nguyên số liệu để phục vụ đối soát.
            bool tienMatHopLe = tienMat >= 0m;
            bool tienCuoiCaHopLe = tienCuoiCa >= 0m;
            bool duLieuTaiChinhHopLe = loiTienDauCa == null
                && tienMatHopLe
                && tienCuoiCaHopLe;
            string? canhBaoSoDu = null;
            if (!tienMatHopLe)
            {
                canhBaoSoDu = caBanHang.TrangThai == 1
                    ? "Số dư tiền mặt trong ca không hợp lệ. Vui lòng kiểm tra và bổ sung tiền trước khi đóng ca."
                    : "Số dư tiền mặt của ca đã đóng không hợp lệ. Vui lòng kiểm tra và đối soát dữ liệu.";
            }
            else if (!tienCuoiCaHopLe)
            {
                canhBaoSoDu = "Số tiền cuối ca không hợp lệ. Vui lòng kiểm tra và đối soát dữ liệu.";
            }
            ViewBag.TienMatHopLe = tienMatHopLe;
            ViewBag.TienCuoiCaHopLe = tienCuoiCaHopLe;
            ViewBag.DuLieuTaiChinhHopLe = duLieuTaiChinhHopLe;
            ViewBag.CanhBaoSoDu = canhBaoSoDu;
            // 5.22. Đối chiếu dữ liệu thanh toán theo từng đơn hàng.
            // Chấp nhận tổng thanh toán lưu trước hoặc sau khi loại điểm thưởng.
            var dsThanhToanTheoDon = dsThanhToan
                .ToLookup(ct => ct.MaHD);
            decimal chenhLechThanhToan = 0m;
            int soDonChenhLech = 0;
            foreach (var hoaDon in dsHoaDonDaThanhToan)
            {
                var chiTiet = dsThanhToanTheoDon[hoaDon.MaHD];
                decimal tongChiTiet = chiTiet
                    .Sum(ct => ct.TongTien);
                decimal diemThuong = chiTiet
                    .Where(ct => string.Equals(
                        ct.MaPTTT?.Trim(),
                        "DIEMTHUONG",
                        StringComparison.OrdinalIgnoreCase))
                    .Sum(ct => ct.TongTien);
                decimal tongHeader = hoaDon.TongTienThanhToan ?? 0m;
                decimal chenhLech = tongHeader == tongChiTiet
                    ? 0m
                    : tongHeader - (tongChiTiet - diemThuong);
                if (chenhLech != 0m)
                {
                    soDonChenhLech++;
                    chenhLechThanhToan += Math.Abs(chenhLech);
                }
            }
            // 5.23. Tính giá trị thực tế của từng đơn hàng.
            var dsGiaTriDonHang = new Dictionary<string, decimal>();
            foreach (var hoaDon in dsHoaDon)
            {
                decimal tongTienHoanTra = dsTienHoanTra
                    .TryGetValue(hoaDon.MaHD, out var tienHoanTra)
                    ? tienHoanTra
                    : 0m;
                decimal giaTriDonHang = 0m;
                // Chỉ tính giá trị của đơn hàng đã thanh toán.
                if (hoaDon.TrangThai == 1
                    || hoaDon.TrangThai == 2
                    || hoaDon.TrangThai == 3)
                {
                    giaTriDonHang = dsThanhToanTheoDon[hoaDon.MaHD]
                        .Where(ct => !string.Equals(
                            ct.MaPTTT?.Trim(),
                            "DIEMTHUONG",
                            StringComparison.OrdinalIgnoreCase))
                        .Sum(ct => ct.TongTien)
                        - (hoaDon.TienThua ?? 0m)
                        - tongTienHoanTra;
                }
                dsGiaTriDonHang[hoaDon.MaHD] = giaTriDonHang;
            }
            // 5.24. Truyền dữ liệu tổng hợp về View.
            ViewBag.TienDauCa = tienDauCa;
            ViewBag.TienBoSung = tienBoSung;
            ViewBag.TongTienCap = tongTienCap;
            ViewBag.TongTienHuy = tongTienHuy;
            ViewBag.TienBanHang = tienBanHang;
            ViewBag.TienTraHang = tienTraHang;
            ViewBag.TienCuoiCa = tienCuoiCa;
            // Chi tiết tiền cuối ca.
            ViewBag.TienThanhToanOnline = tienThanhToanOnline;
            ViewBag.TienMat = tienMat;
            ViewBag.TienThanhToanDiemThuong = 0m;
            ViewBag.TienThanhToanKhac = tienThanhToanKhac;
            ViewBag.ChenhLechThanhToan = chenhLechThanhToan;
            ViewBag.SoDonChenhLech = soDonChenhLech;
            // Chi tiết các phương thức thanh toán.
            ViewBag.TienThanhToanTienMat = tienThanhToanTienMat;
            ViewBag.TienThanhToanChuyenKhoan = tienThanhToanChuyenKhoan;
            ViewBag.TienThanhToanMomo = tienThanhToanMomo;
            ViewBag.TienThanhToanCOD = tienThanhToanCOD;
            // Tổng tiền thanh toán và tiền thừa.
            ViewBag.TongTienThanhToan = tongTienThanhToan;
            ViewBag.TongTienThua = tongTienThua;
            // Giá trị thực tế của từng đơn hàng.
            ViewBag.DanhSachGiaTriDonHang = dsGiaTriDonHang;
            // 5.25. Kiểm tra quyền xem chi tiết đơn hàng.
            ViewBag.XemDonHang = CoQuyen("WEB_BH_DONHANG")
                && CoQuyen("WEB_BH_DH_XEM");
            // 5.26. Kiểm tra quyền đóng ca bán hàng.
            ViewBag.DongCaBanHang = caBanHang.TrangThai == 1
                && CoQuyen("WEB_BH_CA_DONG");
            // Kiểm tra điều kiện tài chính để cho phép đóng ca.
            ViewBag.ChoPhepDongCa = caBanHang.TrangThai == 1
                && CoQuyen("WEB_BH_CA_DONG")
                && duLieuTaiChinhHopLe;
            // 5.27. Lấy danh sách trả hàng trong ca.
            ViewBag.DanhSachTraHang = await _context.TraHangs
                .AsNoTracking()
                .Include(th => th.NhanVien)
                .Where(th => th.MaCa == caBanHang.MaCa)
                .OrderByDescending(th => th.NgayTra)
                .ThenBy(th => th.MaTH)
                .ToListAsync(cancellationToken);
            ViewBag.XemTraHang = CoQuyen("WEB_BH_TRAHANG")
                && CoQuyen("WEB_BH_TH_XEM");
            // 5.28. Hoàn tất đọc dữ liệu và trả về View.
            await transaction.CommitAsync(cancellationToken);
            return View(caBanHang);
        }
        // ==========================================================
        // 6. CHUYỂN HƯỚNG TRANG EDIT
        // ==========================================================
        [HttpGet]
        public IActionResult Edit(string? id)
            => RedirectToAction(nameof(Details), new { id });
        // ==========================================================
        // 7. ĐÓNG CA BÁN HÀNG
        // ==========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DongCa(string? id)
        {
            // 7.1. Kiểm tra quyền đóng ca bán hàng.
            if (!CoQuyen("WEB_BH_CA")
                || !CoQuyen("WEB_BH_CA_XEM")
                || !CoQuyen("WEB_BH_CA_DONG"))
                return ChanDirectLink();
            // 7.2. Kiểm tra mã ca bán hàng.
            if (string.IsNullOrWhiteSpace(id)
                || id.Trim().Length > 50)
                return NotFound();
            id = id.Trim();
            // 7.3. Kiểm tra phạm vi siêu thị.
            var maSTCuaToi = LayMaSTCuaToi();
            if (maSTCuaToi == string.Empty)
                return ChanDirectLink();
            var cancellationToken = HttpContext.RequestAborted;
            // 7.4. Khởi tạo Transaction đóng ca.
            await using var transaction = await _context.Database
                .BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);
            try
            {
                // 7.5. Lấy thông tin ca bán hàng.
                var query = _context.CaBanHangs
                    .Where(ca => ca.MaCa == id);
                if (maSTCuaToi != null)
                    query = query.Where(ca => ca.MaST == maSTCuaToi);
                var caBanHang = await query
                    .SingleOrDefaultAsync(cancellationToken);
                if (caBanHang == null)
                    return NotFound();
                // 7.6. Kiểm tra trạng thái ca bán hàng.
                if (caBanHang.TrangThai != 1)
                {
                    TempData["ErrorMessage"] =
                        "Ca bán hàng không còn ở trạng thái đang mở.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                // 7.7. Lấy toàn bộ lịch sử tiền đầu ca và tiền bổ sung.
                // Bao gồm cả giao dịch còn hiệu lực và đã hủy.
                var dsTienDauCa = await _context.TienDauCas
                    .AsNoTracking()
                    .Where(tdc => tdc.MaCa == caBanHang.MaCa)
                    .ToListAsync(cancellationToken);
                // 7.8. Kiểm tra tính hợp lệ của dữ liệu cấp tiền.
                string? loiTienDauCa = KiemTraDuLieuTienDauCa(
                    caBanHang,
                    dsTienDauCa);
                if (loiTienDauCa != null)
                {
                    TempData["ErrorMessage"] = loiTienDauCa;
                    return RedirectToAction(nameof(Details), new { id });
                }
                // 7.9. Tính tổng tiền được cấp trong ca.
                // Chỉ tính các giao dịch cấp tiền còn hiệu lực.
                decimal tienDauCa = dsTienDauCa
                    .Where(tdc => tdc.Loai == 0
                        && tdc.TrangThai == 1)
                    .Sum(tdc => tdc.SoTien);
                decimal tienBoSung = dsTienDauCa
                    .Where(tdc => tdc.Loai == 1
                        && tdc.TrangThai == 1)
                    .Sum(tdc => tdc.SoTien);
                decimal tongTienCap = tienDauCa + tienBoSung;
                // 7.10. Lấy danh sách đơn hàng đã thanh toán.
                // Không chặn ca có COD chưa thanh toán.
                var hoaDonDaThanhToan = _context.HoaDons
                    .AsNoTracking()
                    .Where(hd => hd.MaCa == id
                        && (hd.TrangThai == 1
                            || hd.TrangThai == 2
                            || hd.TrangThai == 3));
                var dsMaHD = hoaDonDaThanhToan
                    .Select(hd => hd.MaHD);
                // 7.11. Lấy chi tiết thanh toán.
                var dsThanhToan = await _context.ChiTietThanhToans
                    .AsNoTracking()
                    .Where(ct => dsMaHD.Contains(ct.MaHD))
                    .Select(ct => new
                    {
                        ct.MaPTTT,
                        ct.SoTienThanhToan
                    })
                    .ToListAsync(cancellationToken);
                // 7.12. Tính tổng tiền thanh toán thực thu.
                // Điểm thưởng là giảm giá, không phải tiền thực thu.
                decimal tongTienThucThu = dsThanhToan
                    .Where(ct => !string.Equals(
                        ct.MaPTTT?.Trim(),
                        "DIEMTHUONG",
                        StringComparison.OrdinalIgnoreCase))
                    .Sum(ct => ct.SoTienThanhToan);
                // 7.13. Tính tiền thanh toán bằng tiền mặt.
                decimal tienThanhToanTienMat = dsThanhToan
                    .Where(ct => string.Equals(
                        ct.MaPTTT?.Trim(),
                        "TIENMAT",
                        StringComparison.OrdinalIgnoreCase))
                    .Sum(ct => ct.SoTienThanhToan);
                // 7.14. Tính tiền COD đã thanh toán.
                decimal tienThanhToanCOD = dsThanhToan
                    .Where(ct => string.Equals(
                        ct.MaPTTT?.Trim(),
                        "COD",
                        StringComparison.OrdinalIgnoreCase))
                    .Sum(ct => ct.SoTienThanhToan);
                // 7.15. Tính tổng tiền thừa trả khách.
                decimal tongTienThua = await hoaDonDaThanhToan
                    .SumAsync(
                        hd => hd.TienThua ?? 0m,
                        cancellationToken);
                // 7.16. Tính tổng tiền trả hàng trong ca.
                decimal tienTraHang = await _context.TraHangs
                    .AsNoTracking()
                    .Where(th => th.MaCa == id)
                    .SumAsync(
                        th => th.TongTienTra ?? 0m,
                        cancellationToken);
                // 7.17. Tính tiền mặt hiện có.
                // Tổng tiền cấp đã loại bỏ các giao dịch bị hủy.
                decimal tienMat = tongTienCap
                    + tienThanhToanTienMat
                    + tienThanhToanCOD
                    - tongTienThua
                    - tienTraHang;
                // 7.18. Không cho phép đóng ca nếu tiền mặt âm.
                if (tienMat < 0m)
                {
                    TempData["ErrorMessage"] =
                        "Không thể đóng ca vì số dư tiền mặt đang âm. "
                        + "Vui lòng kiểm tra và bổ sung tiền trước khi đóng ca.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                // 7.19. Tính tiền bán hàng thực thu.
                // Không tính tiền đầu ca và tiền bổ sung vào doanh thu.
                decimal tienBanHang = tongTienThucThu
                    - tongTienThua;
                // 7.20. Tính tiền cuối ca.
                // Không trừ tiền đã hủy thêm lần nữa.
                decimal tienCuoiCa = tongTienCap
                    + tienBanHang
                    - tienTraHang;
                // 7.21. Không cho phép lưu tiền cuối ca âm.
                if (tienCuoiCa < 0m)
                {
                    TempData["ErrorMessage"] =
                        "Không thể đóng ca vì số tiền cuối ca không hợp lệ. "
                        + "Vui lòng kiểm tra và đối soát dữ liệu.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                // 7.22. Cập nhật thông tin đóng ca.
                caBanHang.TienCuoiCa = tienCuoiCa;
                caBanHang.ThoiGianDong = DateTime.SpecifyKind(
                    DateTime.UtcNow.AddHours(7),
                    DateTimeKind.Unspecified);
                caBanHang.TrangThai = 0;
                // 7.23. Lưu dữ liệu và hoàn tất Transaction.
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["SuccessMessage"] =
                    "Đóng ca bán hàng thành công.";
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // 7.24. Rollback nếu xảy ra lỗi.
                await transaction.RollbackAsync(CancellationToken.None);
                TempData["ErrorMessage"] =
                    "Không thể đóng ca bán hàng. Vui lòng thử lại.";
            }
            // 7.25. Chuyển về trang chi tiết ca bán hàng.
            return RedirectToAction(nameof(Details), new { id });
        }
        // ==========================================================
        // 8. KIỂM TRA DỮ LIỆU TIỀN ĐẦU CA
        // ==========================================================
        private static string? KiemTraDuLieuTienDauCa(
            CaBanHang caBanHang,
            IReadOnlyCollection<TienDauCa> dsTienDauCa)
        {
            // 8.1. Mỗi ca bắt buộc có đúng một giao dịch đầu ca.
            var dsGiaoDichDauCa = dsTienDauCa
                .Where(tdc => tdc.Loai == 0)
                .ToList();
            if (dsGiaoDichDauCa.Count != 1)
            {
                return "Dữ liệu tiền đầu ca không hợp lệ. "
                    + "Mỗi ca bán hàng phải có đúng một giao dịch đầu ca.";
            }
            // 8.2. Kiểm tra giao dịch tiền đầu ca.
            var giaoDichDauCa = dsGiaoDichDauCa[0];
            if (giaoDichDauCa.MaTDC != $"{caBanHang.MaCa}-DC-001")
            {
                return "Mã giao dịch tiền đầu ca không hợp lệ.";
            }
            if (giaoDichDauCa.SoTien < 0m)
            {
                return "Số tiền đầu ca không được nhỏ hơn 0.";
            }
            // 8.3. Người cấp và nhận tiền đầu ca phải là
            // nhân viên sở hữu ca bán hàng.
            if (giaoDichDauCa.MaNVCapTien != caBanHang.MaNV
                || giaoDichDauCa.MaNVNhanTien != caBanHang.MaNV)
            {
                return "Thông tin nhân viên cấp hoặc nhận tiền đầu ca "
                    + "không khớp với nhân viên mở ca.";
            }
            // 8.4. Kiểm tra toàn bộ lịch sử cấp tiền.
            foreach (var giaoDich in dsTienDauCa)
            {
                // 8.4.1. Kiểm tra mã ca bán hàng.
                if (giaoDich.MaCa != caBanHang.MaCa)
                {
                    return "Giao dịch cấp tiền không thuộc ca bán hàng.";
                }
                // 8.4.2. Kiểm tra loại giao dịch.
                if (giaoDich.Loai != 0 && giaoDich.Loai != 1)
                {
                    return "Loại giao dịch cấp tiền không hợp lệ.";
                }
                // 8.4.3. Kiểm tra thông tin nhân viên cấp tiền.
                if (string.IsNullOrWhiteSpace(giaoDich.MaNVCapTien))
                {
                    return "Giao dịch cấp tiền thiếu thông tin nhân viên cấp tiền.";
                }
                // 8.4.4. Người nhận tiền phải là nhân viên sở hữu ca.
                if (giaoDich.MaNVNhanTien != caBanHang.MaNV)
                {
                    return "Nhân viên nhận tiền không khớp "
                        + "với nhân viên sở hữu ca bán hàng.";
                }
                // 8.4.5. Tiền bổ sung phải lớn hơn 0.
                if (giaoDich.Loai == 1 && giaoDich.SoTien <= 0m)
                {
                    return "Số tiền bổ sung phải lớn hơn 0.";
                }
                // 8.4.6. Kiểm tra trạng thái giao dịch.
                // 0: Đã hủy.
                // 1: Hiệu lực.
                if (giaoDich.TrangThai != 0
                    && giaoDich.TrangThai != 1)
                {
                    return "Trạng thái giao dịch cấp tiền không hợp lệ.";
                }
                // 8.4.7. Kiểm tra giao dịch còn hiệu lực.
                // Giao dịch còn hiệu lực không được chứa thông tin hủy.
                if (giaoDich.TrangThai == 1)
                {
                    if (giaoDich.MaNVHuy != null
                        || giaoDich.ThoiGianHuy != null
                        || giaoDich.LyDoHuy != null)
                    {
                        return "Giao dịch cấp tiền còn hiệu lực "
                            + "không được chứa thông tin hủy.";
                    }
                }
                // 8.4.8. Kiểm tra giao dịch đã hủy.
                if (giaoDich.TrangThai == 0)
                {
                    // Bắt buộc có nhân viên xác nhận hủy.
                    if (string.IsNullOrWhiteSpace(giaoDich.MaNVHuy))
                    {
                        return "Giao dịch đã hủy thiếu thông tin nhân viên hủy.";
                    }
                    // Bắt buộc có thời gian hủy hợp lệ.
                    if (!giaoDich.ThoiGianHuy.HasValue
                        || giaoDich.ThoiGianHuy.Value < giaoDich.ThoiGian)
                    {
                        return "Thời gian hủy giao dịch cấp tiền không hợp lệ.";
                    }
                    // Bắt buộc có lý do hủy.
                    if (string.IsNullOrWhiteSpace(giaoDich.LyDoHuy))
                    {
                        return "Giao dịch đã hủy thiếu lý do hủy.";
                    }
                }
            }
            // 8.5. Dữ liệu tiền đầu ca hợp lệ.
            return null;
        }
    }
}