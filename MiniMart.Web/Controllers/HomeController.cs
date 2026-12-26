using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Helpers;

namespace MiniMart.Web.Controllers
{
    public class HomeController(MiniMartDbContext context) : Controller
    {
        private readonly MiniMartDbContext _context = context;

        // ==================================================
        // 1. DASHBOARD
        // ==================================================
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            if (!PermissionHelper.HasPermission(HttpContext, "WEB_TONGQUAN"))
            {
                HttpContext.Session.SetString("ShowDirectLinkError", "true");
                return RedirectToAction("Profile", "Account");
            }

            var maST = HttpContext.Session.GetString("MaST");

            ViewBag.TongSoSanPham = await _context.SanPhams.CountAsync();
            ViewBag.TongSoNhanVien = await _context.NhanViens
                .CountAsync(x => maST == "ALL" || x.MaST == maST);
            ViewBag.TongSoSieuThi = await _context.SieuThis
                .CountAsync(x => maST == "ALL" || x.MaST == maST);

            return View(new List<dynamic>());
        }

        // ==================================================
        // 2. LẤY DANH SÁCH SIÊU THỊ
        // ==================================================
        [HttpGet]
        public async Task<IActionResult> LayDanhSachSieuThi()
        {
            if (!CoQuyenDashboard())
                return StatusCode(403);

            var maST = HttpContext.Session.GetString("MaST");

            var danhSach = await _context.SieuThis.AsNoTracking()
                .Where(x => maST == "ALL" || x.MaST == maST)
                .OrderBy(x => x.MaST)
                .Select(x => new
                {
                    x.MaST,
                    x.TenST
                })
                .ToListAsync();

            return Json(new
            {
                ChoPhepTatCa = maST == "ALL",
                DanhSachSieuThi = danhSach
            });
        }

        // ==================================================
        // 3. LẤY DỮ LIỆU THỐNG KÊ DASHBOARD
        // ==================================================
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> LayDuLieuDashboard(
            string maST = "ALL",
            DateTime? tuNgay = null,
            DateTime? denNgay = null)
        {
            if (!CoQuyenDashboard())
                return StatusCode(403);

            // 3.1. Kiểm tra phạm vi siêu thị
            var maSTNhanVien = HttpContext.Session.GetString("MaST");

            if (string.IsNullOrEmpty(maSTNhanVien))
                return StatusCode(403);

            if (maSTNhanVien != "ALL")
            {
                if (maST != "ALL" && maST != maSTNhanVien)
                    return StatusCode(403);

                maST = maSTNhanVien;
            }

            if (maST != "ALL" && !await _context.SieuThis.AnyAsync(x => x.MaST == maST))
                return BadRequest(new { ThongBao = "Siêu thị không tồn tại." });

            // 3.2. Xác định khoảng thời gian GMT+7
            var homNay = DateTime.UtcNow.AddHours(7).Date;

            var ngayBatDau = DateTime.SpecifyKind(
                (tuNgay ?? new DateTime(homNay.Year, homNay.Month, 1)).Date,
                DateTimeKind.Unspecified);

            var ngayKetThuc = DateTime.SpecifyKind(
                (denNgay ?? homNay).Date,
                DateTimeKind.Unspecified);

            if (ngayBatDau > ngayKetThuc)
                return BadRequest(new { ThongBao = "Khoảng thời gian không hợp lệ." });

            if ((ngayKetThuc - ngayBatDau).TotalDays + 1 > 366)
                return BadRequest(new { ThongBao = "Chỉ thống kê tối đa 366 ngày." });

            var ngayKetThucLoaiTru = ngayKetThuc.AddDays(1);

            // 3.3. Dữ liệu siêu thị và ca bán hàng
            var sieuThi = _context.SieuThis.AsNoTracking()
                .Where(x => maST == "ALL" || x.MaST == maST);

            var caBanHang = _context.CaBanHangs.AsNoTracking()
                .Where(x => maST == "ALL" || x.MaST == maST);

            // 3.4. Dữ liệu hóa đơn trong khoảng thời gian
            var hoaDon = from hd in _context.HoaDons.AsNoTracking()
                         join ca in caBanHang on hd.MaCa equals ca.MaCa
                         where hd.NgayLap >= ngayBatDau
                            && hd.NgayLap < ngayKetThucLoaiTru
                         select new
                         {
                             hd.MaHD,
                             hd.MaKH,
                             hd.MaCa,
                             hd.NgayLap,
                             hd.TrangThai,
                             hd.TongTienTruocThue,
                             hd.TongTienThue,
                             hd.TongTien,
                             hd.TongTienThanhToan,
                             hd.TienThua,
                             ca.MaST,
                             ca.MaPOS
                         };

            // Chỉ tính hóa đơn đã thanh toán hoặc có trả hàng
            var hoaDonDaThanhToan = hoaDon.Where(x =>
                x.TrangThai == 1 ||
                x.TrangThai == 2 ||
                x.TrangThai == 3);

            // 3.5. Dữ liệu trả hàng
            var traHang = from th in _context.TraHangs.AsNoTracking()
                          join ca in caBanHang on th.MaCa equals ca.MaCa
                          where th.NgayTra >= ngayBatDau
                             && th.NgayTra < ngayKetThucLoaiTru
                          select new
                          {
                              th.MaTH,
                              th.MaHD,
                              th.NgayTra,
                              th.TongTienTra,
                              th.TongTienTruocThue,
                              th.TongTienThue,
                              ca.MaST,
                              ca.MaPOS
                          };

            // ==================================================
            // 4. THỐNG KÊ DOANH THU
            // ==================================================

            // 4.1. Bán hàng
            var tongTienBan = await hoaDonDaThanhToan
                .SumAsync(x => (decimal?)x.TongTienThanhToan - (decimal?)x.TienThua) ?? 0;

            var tienBanTruocThue = await hoaDonDaThanhToan
                .SumAsync(x => (decimal?)x.TongTienTruocThue) ?? 0;

            var tienThueBan = await hoaDonDaThanhToan
                .SumAsync(x => (decimal?)x.TongTienThue) ?? 0;

            var soHoaDonDaThanhToan = await hoaDonDaThanhToan.CountAsync();

            // 4.2. Trả hàng
            var tongTienTra = await traHang
                .SumAsync(x => (decimal?)x.TongTienTra) ?? 0;

            var tienTraTruocThue = await traHang
                .SumAsync(x => (decimal?)x.TongTienTruocThue) ?? 0;

            var tienThueTra = await traHang
                .SumAsync(x => (decimal?)x.TongTienThue) ?? 0;

            var soPhieuTraHang = await traHang.CountAsync();

            // 4.3. Doanh thu thuần
            var doanhThuThuan = tongTienBan - tongTienTra;
            var doanhThuTruocThue = tienBanTruocThue - tienTraTruocThue;
            var tienThueDoanhThu = tienThueBan - tienThueTra;

            var giaTriDonTrungBinh = soHoaDonDaThanhToan > 0
                ? tongTienBan / soHoaDonDaThanhToan
                : 0;

            // ==================================================
            // 5. THỐNG KÊ CHI TIẾT THUẾ
            // ==================================================

            // 5.1. Lấy danh mục thuế từ Database
            // Bao gồm cả thuế ngừng sử dụng để thống kê giao dịch cũ
            var danhSachThue = await _context.Thues.AsNoTracking()
                .Select(x => new
                {
                    x.MaThue,
                    x.TenThue,
                    ThueSuat = (decimal?)x.ThueSuat
                })
                .ToListAsync();

            // 5.2. Thống kê thuế bán hàng theo thuế suất giao dịch
            var thueBanHang = await (
                from ct in _context.ChiTietHoaDons.AsNoTracking()
                join hd in hoaDonDaThanhToan on ct.MaHD equals hd.MaHD
                group ct by ct.ThueSuat into g
                select new
                {
                    ThueSuat = (decimal?)g.Key,
                    TienThue = g.Sum(x => (decimal?)x.TienThue) ?? 0,
                    SoDongGiaoDich = g.Count()
                })
                .ToListAsync();

            // 5.3. Thống kê thuế trả hàng theo thuế suất giao dịch
            var thueTraHang = await (
                from ct in _context.ChiTietTraHangs.AsNoTracking()
                join th in traHang on ct.MaTH equals th.MaTH
                group ct by ct.ThueSuat into g
                select new
                {
                    ThueSuat = (decimal?)g.Key,
                    TienThue = g.Sum(x => (decimal?)x.ThanhTienTra
                        - (decimal?)x.SoLuongTra * (decimal?)x.DonGiaTra) ?? 0,
                    SoDongGiaoDich = g.Count()
                })
                .ToListAsync();

            // 5.4. Lấy tên thuế từ danh mục theo thuế suất
            // Không tự gán tên nếu không xác định được chính xác loại thuế
            string LayTenThue(decimal? thueSuat)
            {
                var danhSachTen = danhSachThue
                    .Where(x => x.ThueSuat == thueSuat)
                    .Select(x => x.TenThue)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct()
                    .ToList();

                if (danhSachTen.Count == 1)
                    return danhSachTen[0]!;

                if (thueSuat.HasValue)
                    return $"Thuế suất {thueSuat.Value:0.##}%";

                return "Thuế chưa xác định";
            }

            // 5.5. Chi tiết thuế bán hàng
            var chiTietThueBanHang = thueBanHang
                .Where(x => x.SoDongGiaoDich > 0)
                .OrderBy(x => x.ThueSuat)
                .Select(x => new
                {
                    TenThue = LayTenThue(x.ThueSuat),
                    x.ThueSuat,
                    x.TienThue
                })
                .ToList();

            // 5.6. Chi tiết thuế trả hàng
            var chiTietThueTraHang = thueTraHang
                .Where(x => x.SoDongGiaoDich > 0)
                .OrderBy(x => x.ThueSuat)
                .Select(x => new
                {
                    TenThue = LayTenThue(x.ThueSuat),
                    x.ThueSuat,
                    x.TienThue
                })
                .ToList();

            // 5.7. Chi tiết thuế doanh thu
            // Chỉ lấy thuế suất có phát sinh bán hàng hoặc trả hàng
            var danhSachThueSuatPhatSinh = thueBanHang
                .Select(x => x.ThueSuat)
                .Union(thueTraHang.Select(x => x.ThueSuat))
                .OrderBy(x => x)
                .ToList();

            var chiTietThueDoanhThu = danhSachThueSuatPhatSinh
                .Select(thueSuat =>
                {
                    var tienBan = thueBanHang
                        .Where(x => x.ThueSuat == thueSuat)
                        .Sum(x => x.TienThue);

                    var tienTra = thueTraHang
                        .Where(x => x.ThueSuat == thueSuat)
                        .Sum(x => x.TienThue);

                    return new
                    {
                        TenThue = LayTenThue(thueSuat),
                        ThueSuat = thueSuat,
                        TienThue = tienBan - tienTra
                    };
                })
                .ToList();

            // 5.8. Tổng hợp dữ liệu cho 3 Group Box
            var thongKeDoanhThu = new
            {
                TongTien = doanhThuThuan,
                TienTruocThue = doanhThuTruocThue,
                TienThue = tienThueDoanhThu,
                GiaTriDonTrungBinh = giaTriDonTrungBinh,
                ChiTietThue = chiTietThueDoanhThu
            };

            var thongKeBanHang = new
            {
                TongTien = tongTienBan,
                TienTruocThue = tienBanTruocThue,
                TienThue = tienThueBan,
                SoDonHang = soHoaDonDaThanhToan,
                ChiTietThue = chiTietThueBanHang
            };

            var thongKeTraHang = new
            {
                TongTien = tongTienTra,
                TienTruocThue = tienTraTruocThue,
                TienThue = tienThueTra,
                SoPhieuTraHang = soPhieuTraHang,
                ChiTietThue = chiTietThueTraHang
            };

            // ==================================================
            // 6. THỐNG KÊ TRẠNG THÁI ĐƠN HÀNG
            // ==================================================
            var thongKeDonHang = new
            {
                TongSoDonHang = await hoaDon.CountAsync(),
                ChuaThanhToan = await hoaDon.CountAsync(x => x.TrangThai == 0),
                HoanThanh = await hoaDon.CountAsync(x => x.TrangThai == 1),
                TraHangMotPhan = await hoaDon.CountAsync(x => x.TrangThai == 2),
                TraHangToanBo = await hoaDon.CountAsync(x => x.TrangThai == 3),
                DaHuy = await hoaDon.CountAsync(x => x.TrangThai == 4)
            };

            // ==================================================
            // 7. BIỂU ĐỒ DOANH THU THEO NGÀY
            // ==================================================

            // 7.1. Tổng hợp tiền bán hàng theo ngày
            // Loại bỏ ngày null và sử dụng GetValueOrDefault để tránh CS8629
            var tienBanTheoNgay = await hoaDonDaThanhToan
                .Where(x => x.NgayLap.HasValue)
                .GroupBy(x => x.NgayLap!.Value.Date)
                .Select(g => new
                {
                    Ngay = g.Key,
                    DoanhThu = g.Sum(x => (decimal?)x.TongTienThanhToan - (decimal?)x.TienThua) ?? 0,
                    SoHoaDon = g.Count()
                })
                .ToListAsync();

            // 7.2. Tổng hợp tiền trả hàng theo ngày
            var tienTraTheoNgay = await traHang
                .Where(x => x.NgayTra.HasValue)
                .GroupBy(x => x.NgayTra!.Value.Date)
                .Select(g => new
                {
                    Ngay = g.Key,
                    TienTra = g.Sum(x => (decimal?)x.TongTienTra) ?? 0
                })
                .ToListAsync();

            // 7.3. Tổng hợp dữ liệu biểu đồ
            var bieuDoDoanhThu = Enumerable
                .Range(0, (ngayKetThuc - ngayBatDau).Days + 1)
                .Select(i =>
                {
                    var ngay = ngayBatDau.AddDays(i);
                    var ban = tienBanTheoNgay.FirstOrDefault(x => x.Ngay == ngay);
                    var tra = tienTraTheoNgay.FirstOrDefault(x => x.Ngay == ngay);

                    return new
                    {
                        Ngay = ngay.ToString("dd/MM/yyyy"),
                        DoanhThu = (ban?.DoanhThu ?? 0) - (tra?.TienTra ?? 0),
                        SoHoaDon = ban?.SoHoaDon ?? 0
                    };
                })
                .ToList();

            // ==================================================
            // 8. DOANH THU THEO SIÊU THỊ
            // ==================================================
            var danhSachSieuThi = await sieuThi
                .Select(x => new { x.MaST, x.TenST })
                .ToListAsync();

            var tienBanTheoSieuThi = await hoaDonDaThanhToan
                .GroupBy(x => x.MaST)
                .Select(g => new
                {
                    MaST = g.Key,
                    DoanhThu = g.Sum(x => (decimal?)x.TongTienThanhToan - (decimal?)x.TienThua) ?? 0,
                    SoHoaDon = g.Count()
                })
                .ToListAsync();

            var tienTraTheoSieuThi = await traHang
                .GroupBy(x => x.MaST)
                .Select(g => new
                {
                    MaST = g.Key,
                    TienTra = g.Sum(x => (decimal?)x.TongTienTra) ?? 0
                })
                .ToListAsync();

            var doanhThuTheoSieuThi = danhSachSieuThi
                .Select(st =>
                {
                    var ban = tienBanTheoSieuThi.FirstOrDefault(x => x.MaST == st.MaST);
                    var tra = tienTraTheoSieuThi.FirstOrDefault(x => x.MaST == st.MaST);

                    return new
                    {
                        st.MaST,
                        st.TenST,
                        DoanhThu = (ban?.DoanhThu ?? 0) - (tra?.TienTra ?? 0),
                        SoHoaDon = ban?.SoHoaDon ?? 0
                    };
                })
                .OrderByDescending(x => x.DoanhThu)
                .ToList();

            // ==================================================
            // 9. PHƯƠNG THỨC THANH TOÁN
            // ==================================================
            var phuongThucThanhToan = await (
                from ct in _context.ChiTietThanhToans.AsNoTracking()
                join hd in hoaDonDaThanhToan on ct.MaHD equals hd.MaHD
                join pt in _context.PTThanhToans.AsNoTracking()
                    on ct.MaPTTT equals pt.MaPTTT
                group ct by new { pt.MaPTTT, pt.TenPTTT } into g
                select new
                {
                    g.Key.MaPTTT,
                    g.Key.TenPTTT,
                    TongTien = g.Sum(x => (decimal?)x.SoTienThanhToan) ?? 0
                })
                .OrderByDescending(x => x.TongTien)
                .ToListAsync();

            // ==================================================
            // 10. THỐNG KÊ KHÁCH HÀNG
            // ==================================================
            const string maKhachVangLai = "KHVLMINIMART";

            var hoaDonThanhVien = hoaDonDaThanhToan.Where(x =>
                x.MaKH != null &&
                x.MaKH != "" &&
                x.MaKH != maKhachVangLai);

            var khachHangTrongKy = await hoaDonThanhVien
                .GroupBy(x => x.MaKH)
                .Select(g => new
                {
                    MaKH = g.Key,
                    SoDonHang = g.Count(),
                    TongChiTieu = g.Sum(x =>
                        (decimal?)x.TongTienThanhToan - (decimal?)x.TienThua) ?? 0
                })
                .ToListAsync();

            var soKhachThanhVien = khachHangTrongKy.Count;
            var soKhachQuayLai = khachHangTrongKy.Count(x => x.SoDonHang >= 2);

            var soDonThanhVien = await hoaDonThanhVien.CountAsync();
            var soDonVangLai = soHoaDonDaThanhToan - soDonThanhVien;

            var danhSachMaKH = khachHangTrongKy
                .Select(x => x.MaKH)
                .ToList();

            var thongTinKhachHang = await _context.KhachHangs.AsNoTracking()
                .Where(x => danhSachMaKH.Contains(x.MaKH))
                .Select(x => new
                {
                    x.MaKH,
                    x.TenKH,
                    x.DiemTichLuy,
                    x.DiemSuDung,
                    x.DiemKhaDung
                })
                .ToListAsync();

            var thongKeKhachHang = new
            {
                KhachHangThanhVien = soKhachThanhVien,
                KhachHangQuayLai = soKhachQuayLai,
                TyLeQuayLai = soKhachThanhVien > 0
                    ? Math.Round((decimal)soKhachQuayLai / soKhachThanhVien * 100, 1)
                    : 0,
                SoDonThanhVien = soDonThanhVien,
                SoDonVangLai = soDonVangLai,
                TongDiemTichLuy = thongTinKhachHang.Sum(x => x.DiemTichLuy),
                TongDiemSuDung = thongTinKhachHang.Sum(x => x.DiemSuDung),
                TongDiemKhaDung = thongTinKhachHang.Sum(x => x.DiemKhaDung)
            };

            // ==================================================
            // 11. TOP 5 KHÁCH HÀNG CHI TIÊU CAO NHẤT
            // ==================================================
            var topKhachHang = khachHangTrongKy
                .Join(thongTinKhachHang,
                    hd => hd.MaKH,
                    kh => kh.MaKH,
                    (hd, kh) => new
                    {
                        kh.MaKH,
                        kh.TenKH,
                        hd.SoDonHang,
                        hd.TongChiTieu,
                        kh.DiemKhaDung
                    })
                .OrderByDescending(x => x.TongChiTieu)
                .Take(5)
                .ToList();

            // ==================================================
            // 12. TOP 5 ĐƠN HÀNG GIÁ TRỊ CAO NHẤT
            // ==================================================
            var topDonHang = await (
                from hd in hoaDonDaThanhToan
                join st in _context.SieuThis.AsNoTracking()
                    on hd.MaST equals st.MaST
                join kh in _context.KhachHangs.AsNoTracking()
                    on hd.MaKH equals kh.MaKH into khGroup
                from kh in khGroup.DefaultIfEmpty()
                orderby hd.TongTienThanhToan - hd.TienThua descending
                select new
                {
                    hd.MaHD,
                    hd.NgayLap,
                    hd.MaKH,
                    TenKH = kh == null ? "Khách vãng lai" : kh.TenKH,
                    hd.MaST,
                    st.TenST,
                    hd.MaPOS,
                    hd.TrangThai,
                    TongTien = hd.TongTienThanhToan - hd.TienThua
                })
                .Take(5)
                .ToListAsync();

            // ==================================================
            // 13. TOP 5 SẢN PHẨM BÁN CHẠY
            // ==================================================
            var thongKeSanPham = await (
                from ct in _context.ChiTietHoaDons.AsNoTracking()
                join hd in hoaDonDaThanhToan on ct.MaHD equals hd.MaHD
                join sp in _context.SanPhams.AsNoTracking()
                    on ct.MaSP equals sp.MaSP
                group ct by new { sp.MaSP, sp.TenSP } into g
                select new
                {
                    g.Key.MaSP,
                    g.Key.TenSP,
                    SoLuongBan = g.Sum(x => x.SoLuong),
                    DoanhThu = g.Sum(x => (decimal?)x.ThanhTien) ?? 0
                })
                .ToListAsync();

            var topSanPhamBanChay = thongKeSanPham
                .OrderByDescending(x => x.SoLuongBan)
                .Take(5)
                .ToList();

            var topSanPhamDoanhThu = thongKeSanPham
                .OrderByDescending(x => x.DoanhThu)
                .Take(5)
                .ToList();

            // ==================================================
            // 14. DOANH THU THEO DANH MỤC
            // ==================================================
            var doanhThuTheoDanhMuc = await (
                from ct in _context.ChiTietHoaDons.AsNoTracking()
                join hd in hoaDonDaThanhToan on ct.MaHD equals hd.MaHD
                join sp in _context.SanPhams.AsNoTracking()
                    on ct.MaSP equals sp.MaSP
                join dm in _context.DanhMucs.AsNoTracking()
                    on sp.MaDM equals dm.MaDM
                group ct by new { dm.MaDM, dm.TenDanhMuc } into g
                select new
                {
                    g.Key.MaDM,
                    g.Key.TenDanhMuc,
                    SoLuongBan = g.Sum(x => x.SoLuong),
                    DoanhThu = g.Sum(x => (decimal?)x.ThanhTien) ?? 0
                })
                .OrderByDescending(x => x.DoanhThu)
                .ToListAsync();

            // ==================================================
            // 15. THỐNG KÊ TỒN KHO
            // ==================================================
            const int nguongTonKho = 10;

            var tonKho = _context.SanPhamTonKhos.AsNoTracking()
                .Where(x => (maST == "ALL" || x.MaST == maST)
                    && x.TrangThaiKinhDoanh == 1);

            var canhBaoTonKho = await (
                from tk in tonKho
                join sp in _context.SanPhams.AsNoTracking()
                    on tk.MaSP equals sp.MaSP
                join st in _context.SieuThis.AsNoTracking()
                    on tk.MaST equals st.MaST
                where tk.SoLuongTon < nguongTonKho
                orderby tk.SoLuongTon
                select new
                {
                    tk.MaSP,
                    sp.TenSP,
                    tk.MaST,
                    st.TenST,
                    tk.SoLuongTon,
                    TrangThai = tk.SoLuongTon <= 0 ? "Hết hàng" : "Sắp hết hàng"
                })
                .Take(10)
                .ToListAsync();

            var thongKeTonKho = new
            {
                TongSoSanPham = await tonKho.Select(x => x.MaSP).Distinct().CountAsync(),
                TongSoLuongTon = await tonKho.SumAsync(x => x.SoLuongTon),
                SanPhamHetHang = await tonKho.CountAsync(x => x.SoLuongTon <= 0),
                SanPhamSapHet = await tonKho.CountAsync(x =>
                    x.SoLuongTon > 0 && x.SoLuongTon < nguongTonKho),
                NguongTonKho = nguongTonKho
            };

            // ==================================================
            // 16. TRẠNG THÁI VẬN HÀNH
            // ==================================================
            var thongKeVanHanh = new
            {
                TongSoSieuThi = await sieuThi.CountAsync(),
                SieuThiHoatDong = await sieuThi.CountAsync(x => x.TrangThai == 1),

                TongSoPOS = await _context.POS.CountAsync(x =>
                    maST == "ALL" || x.MaST == maST),

                POSHoatDong = await _context.POS.CountAsync(x =>
                    (maST == "ALL" || x.MaST == maST) && x.TrangThai == 1),

                TongSoNhanVien = await _context.NhanViens.CountAsync(x =>
                    maST == "ALL" || x.MaST == maST),

                NhanVienHoatDong = await _context.NhanViens.CountAsync(x =>
                    (maST == "ALL" || x.MaST == maST) && x.TrangThai == 1),

                CaDangMo = await caBanHang.CountAsync(x => x.TrangThai == 1)
            };

            // ==================================================
            // 17. TRẢ VỀ DỮ LIỆU DASHBOARD
            // ==================================================
            return Json(new
            {
                ThanhCong = true,

                BoLoc = new
                {
                    MaST = maST,
                    TuNgay = ngayBatDau.ToString("yyyy-MM-dd"),
                    DenNgay = ngayKetThuc.ToString("yyyy-MM-dd")
                },

                // Giữ cấu trúc cũ để tương thích giao diện hiện tại
                TongQuan = new
                {
                    TongTienBan = tongTienBan,
                    TongTienTra = tongTienTra,
                    DoanhThuThuan = doanhThuThuan,
                    DoanhThuTruocThue = doanhThuTruocThue,
                    TienThue = tienThueDoanhThu,
                    SoHoaDonDaThanhToan = soHoaDonDaThanhToan,
                    GiaTriDonTrungBinh = giaTriDonTrungBinh
                },

                // Dữ liệu 3 Group Box
                ThongKeDoanhThu = thongKeDoanhThu,
                ThongKeBanHang = thongKeBanHang,
                ThongKeTraHang = thongKeTraHang,

                // Các thống kê hiện tại
                ThongKeDonHang = thongKeDonHang,
                BieuDoDoanhThu = bieuDoDoanhThu,
                DoanhThuTheoSieuThi = doanhThuTheoSieuThi,
                PhuongThucThanhToan = phuongThucThanhToan,
                ThongKeKhachHang = thongKeKhachHang,
                TopKhachHang = topKhachHang,
                TopDonHang = topDonHang,
                TopSanPhamBanChay = topSanPhamBanChay,
                TopSanPhamDoanhThu = topSanPhamDoanhThu,
                DoanhThuTheoDanhMuc = doanhThuTheoDanhMuc,
                ThongKeTonKho = thongKeTonKho,
                CanhBaoTonKho = canhBaoTonKho,
                ThongKeVanHanh = thongKeVanHanh,

                ThoiGianCapNhat = DateTime.UtcNow.AddHours(7)
                    .ToString("dd/MM/yyyy HH:mm:ss")
            });
        }

        // ==================================================
        // 18. KIỂM TRA QUYỀN DASHBOARD
        // ==================================================
        private bool CoQuyenDashboard()
        {
            return !string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV"))
                && PermissionHelper.HasPermission(HttpContext, "WEB_TONGQUAN");
        }

        // ==================================================
        // 19. TRANG LỖI
        // ==================================================
        [ActionName("NotFound")]
        public IActionResult HienThiLoi(int? id)
        {
            var maLoi = id ?? 404;

            Response.StatusCode = maLoi;
            ViewBag.MaLoi = maLoi;

            return View("404");
        }
    }
}