using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.DTOs;
using MiniMart.Web.Helpers;
using MiniMart.Web.Services;
using System.Text.Json;

namespace MiniMart.Web.Controllers
{
    public class ThongKeController(MiniMartDbContext context) : Controller
    {
        private readonly MiniMartDbContext _context = context;
        private const string QuyenThongKeDoanhThu = "WEB_TK_DOANHTHU";

        #region 1. CHỨC NĂNG DÙNG CHUNG

        // 1.1. Kiểm tra quyền thống kê
        private bool CoQuyenThongKe(string maQuyen)
        {
            return !string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV"))
                && !string.IsNullOrEmpty(HttpContext.Session.GetString("MaST"))
                && PermissionHelper.HasPermission(HttpContext, maQuyen);
        }

        // 1.2. Lấy thời gian Việt Nam GMT+7
        private static DateTime LayThoiGianVietNam()
        {
            return DateTime.SpecifyKind(DateTime.UtcNow.AddHours(7), DateTimeKind.Unspecified);
        }

        // 1.3. Tạo khóa lưu báo cáo theo loại báo cáo và tài khoản
        private string LayKhoaBaoCao(string loaiBaoCao)
        {
            var maNV = HttpContext.Session.GetString("MaNV") ?? "";
            return $"ThongKe_{loaiBaoCao}_{maNV}";
        }

        // 1.4. Lưu kết quả thống kê vào Session
        private void LuuBaoCao<T>(string loaiBaoCao, T baoCao)
        {
            var duLieu = JsonSerializer.Serialize(baoCao);
            HttpContext.Session.SetString(LayKhoaBaoCao(loaiBaoCao), duLieu);
        }

        // 1.5. Lấy kết quả thống kê đã lưu
        private T? LayBaoCaoDaLuu<T>(string loaiBaoCao) where T : class
        {
            var khoa = LayKhoaBaoCao(loaiBaoCao);
            var duLieu = HttpContext.Session.GetString(khoa);

            if (string.IsNullOrWhiteSpace(duLieu))
                return null;

            try
            {
                return JsonSerializer.Deserialize<T>(duLieu);
            }
            catch (JsonException)
            {
                HttpContext.Session.Remove(khoa);
                return null;
            }
        }

        // 1.6. Kiểm tra phạm vi siêu thị
        private bool CoQuyenSieuThi(string maST)
        {
            var maSTNhanVien = HttpContext.Session.GetString("MaST");

            return !string.IsNullOrEmpty(maSTNhanVien)
                && (maSTNhanVien == "ALL" || maSTNhanVien == maST);
        }

        // 1.7. Danh sách thời gian theo cách thống kê
        private static string[] LayDanhSachThoiGian(string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" =>
                [
                    "HOMNAY",
                    "HOMQUA",
                    "TUANNAY",
                    "TUANTRUOC",
                    "THANGNAY",
                    "THANGTRUOC",
                    "TUYCHON"
                ],
                "THANG" =>
                [
                    "THANGNAY",
                    "THANGTRUOC",
                    "3THANG",
                    "6THANG",
                    "NAMNAY",
                    "NAMTRUOC",
                    "TUYCHON"
                ],
                "QUY" =>
                [
                    "QUYNAY",
                    "QUYTRUOC",
                    "4QUY",
                    "NAMNAY",
                    "NAMTRUOC",
                    "TUYCHON"
                ],
                "NAM" =>
                [
                    "NAMNAY",
                    "NAMTRUOC",
                    "3NAM",
                    "5NAM",
                    "TATCA",
                    "TUYCHON"
                ],
                _ => []
            };
        }

        // 1.8. Thời gian mặc định
        private static string LayThoiGianMacDinh(string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" => "THANGNAY",
                "THANG" => "NAMNAY",
                "QUY" => "NAMNAY",
                "NAM" => "3NAM",
                _ => "THANGNAY"
            };
        }

        // 1.9. Xác định ngày đầu tuần
        private static DateTime LayNgayDauTuan(DateTime ngay)
        {
            var khoangCach = ((int)ngay.DayOfWeek + 6) % 7;
            return ngay.Date.AddDays(-khoangCach);
        }

        // 1.10. Xác định ngày đầu quý
        private static DateTime LayNgayDauQuy(DateTime ngay)
        {
            var thangDauQuy = ((ngay.Month - 1) / 3) * 3 + 1;
            return new DateTime(ngay.Year, thangDauQuy, 1);
        }

        // 1.11. Xác định khoảng thời gian thống kê
        private async Task<(DateTime TuNgay, DateTime DenNgay)> XacDinhKhoangThoiGianAsync(
            string thoiGian, string maST, string maPOS, DateTime? tuNgay = null, DateTime? denNgay = null)
        {
            var homNay = LayThoiGianVietNam().Date;
            var dauTuan = LayNgayDauTuan(homNay);
            var dauThang = new DateTime(homNay.Year, homNay.Month, 1);
            var dauQuy = LayNgayDauQuy(homNay);
            var dauNam = new DateTime(homNay.Year, 1, 1);
            var cuoiNam = new DateTime(homNay.Year, 12, 31);

            switch (thoiGian)
            {
                case "HOMNAY":
                    return (homNay, homNay);

                case "HOMQUA":
                    return (homNay.AddDays(-1), homNay.AddDays(-1));

                case "TUANNAY":
                    return (dauTuan, dauTuan.AddDays(6));

                case "TUANTRUOC":
                    return (dauTuan.AddDays(-7), dauTuan.AddDays(-1));

                case "THANGNAY":
                    return (dauThang, dauThang.AddMonths(1).AddDays(-1));

                case "THANGTRUOC":
                    return (dauThang.AddMonths(-1), dauThang.AddDays(-1));

                case "3THANG":
                    return (dauThang.AddMonths(-2), dauThang.AddMonths(1).AddDays(-1));

                case "6THANG":
                    return (dauThang.AddMonths(-5), dauThang.AddMonths(1).AddDays(-1));

                case "QUYNAY":
                    return (dauQuy, dauQuy.AddMonths(3).AddDays(-1));

                case "QUYTRUOC":
                    return (dauQuy.AddMonths(-3), dauQuy.AddDays(-1));

                case "4QUY":
                    return (dauQuy.AddMonths(-9), dauQuy.AddMonths(3).AddDays(-1));

                case "NAMNAY":
                    return (dauNam, cuoiNam);

                case "NAMTRUOC":
                    return (dauNam.AddYears(-1), dauNam.AddDays(-1));

                case "3NAM":
                    return (dauNam.AddYears(-2), cuoiNam);

                case "5NAM":
                    return (dauNam.AddYears(-4), cuoiNam);

                case "TATCA":
                    var ngayDauTien = await LayNgayGiaoDichDauTienAsync(maST, maPOS);
                    return (ngayDauTien?.Date ?? dauNam, cuoiNam);

                case "TUYCHON":
                    return (tuNgay?.Date ?? homNay, denNgay?.Date ?? homNay);

                default:
                    return (dauThang, dauThang.AddMonths(1).AddDays(-1));
            }
        }

        // 1.12. Lấy ngày giao dịch đầu tiên
        private async Task<DateTime?> LayNgayGiaoDichDauTienAsync(string maST, string maPOS)
        {
            var caBanHang = _context.CaBanHangs.AsNoTracking()
                .Where(x => (maST == "ALL" || x.MaST == maST)
                    && (maPOS == "ALL" || x.MaPOS == maPOS));

            var ngayBanDauTien = await (
                from hd in _context.HoaDons.AsNoTracking()
                join ca in caBanHang on hd.MaCa equals ca.MaCa
                where hd.TrangThai == 1 || hd.TrangThai == 2 || hd.TrangThai == 3
                select (DateTime?)hd.NgayLap
            ).MinAsync();

            var ngayTraDauTien = await (
                from th in _context.TraHangs.AsNoTracking()
                join ca in caBanHang on th.MaCa equals ca.MaCa
                select (DateTime?)th.NgayTra
            ).MinAsync();

            DateTime? ngayDauTien = null;

            if (ngayBanDauTien.HasValue)
                ngayDauTien = ngayBanDauTien.GetValueOrDefault().Date;

            if (ngayTraDauTien.HasValue &&
                (!ngayDauTien.HasValue || ngayTraDauTien < ngayDauTien))
            {
                ngayDauTien = ngayTraDauTien.GetValueOrDefault().Date;
            }

            return ngayDauTien;
        }

        // 1.13. Xác định ngày đầu kỳ thống kê
        private static DateTime LayNgayDauKy(DateTime ngay, string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" => ngay.Date,
                "THANG" => new DateTime(ngay.Year, ngay.Month, 1),
                "QUY" => LayNgayDauQuy(ngay),
                "NAM" => new DateTime(ngay.Year, 1, 1),
                _ => ngay.Date
            };
        }

        // 1.14. Xác định ngày đầu kỳ tiếp theo
        private static DateTime LayNgayDauKyTiepTheo(DateTime ngay, string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" => ngay.AddDays(1),
                "THANG" => ngay.AddMonths(1),
                "QUY" => ngay.AddMonths(3),
                "NAM" => ngay.AddYears(1),
                _ => ngay.AddDays(1)
            };
        }

        // 1.15. Định dạng tên kỳ thống kê
        private static string LayTenKyThongKe(DateTime ngay, string thongKeTheo)
        {
            return thongKeTheo switch
            {
                "NGAY" => ngay.ToString("dd/MM/yyyy"),
                "TUAN" => $"{ngay:dd/MM/yyyy} - {ngay.AddDays(6):dd/MM/yyyy}",
                "THANG" => $"Tháng {ngay:MM/yyyy}",
                "QUY" => $"Quý {(ngay.Month - 1) / 3 + 1}/{ngay.Year}",
                "NAM" => $"Năm {ngay.Year}",
                _ => ngay.ToString("dd/MM/yyyy")
            };
        }

        // 1.16. Lấy tên siêu thị
        private async Task<string> LayTenSieuThiAsync(string maST)
        {
            if (maST == "ALL")
                return "Tất cả siêu thị";

            return await _context.SieuThis.AsNoTracking()
                .Where(x => x.MaST == maST)
                .Select(x => x.TenST)
                .FirstOrDefaultAsync() ?? maST;
        }

        // 1.17. Lấy tên thiết bị POS
        private async Task<string> LayTenPOSAsync(string maST, string maPOS)
        {
            if (maPOS == "ALL")
                return "Tất cả POS";

            return await _context.POS.AsNoTracking()
                .Where(x => x.MaST == maST && x.MaPOS == maPOS)
                .Select(x => x.TenPOS)
                .FirstOrDefaultAsync() ?? maPOS;
        }

        // 1.18. Lấy thông tin người lập báo cáo
        private async Task<string> LayNguoiLapBaoCaoAsync()
        {
            var maNV = HttpContext.Session.GetString("MaNV") ?? "";

            return await _context.NhanViens.AsNoTracking()
                .Where(x => x.MaNV == maNV)
                .Select(x => x.HoTen)
                .FirstOrDefaultAsync() ?? maNV;
        }

        #endregion

        #region 2. THỐNG KÊ DOANH THU TỔNG HỢP

        private const string LoaiBaoCaoDoanhThu = "DOANHTHU";

        // 2.1. Kiểm tra quyền thống kê doanh thu
        private bool CoQuyenThongKeDoanhThu()
        {
            return CoQuyenThongKe(QuyenThongKeDoanhThu);
        }

        // 2.2. Hiển thị trang thống kê doanh thu
        [HttpGet]
        public async Task<IActionResult> DoanhThu()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            if (!CoQuyenThongKeDoanhThu())
            {
                HttpContext.Session.SetString("ShowDirectLinkError", "true");
                return RedirectToAction("Profile", "Account");
            }

            var duLieu = await KhoiTaoDuLieuAsync();
            return View(duLieu);
        }

        // 2.3. Khởi tạo dữ liệu trang thống kê
        private async Task<KhoiTaoThongKeDoanhThuDTO> KhoiTaoDuLieuAsync()
        {
            var maSTNhanVien = HttpContext.Session.GetString("MaST") ?? "";
            var homNay = LayThoiGianVietNam().Date;

            var danhSachSieuThi = await _context.SieuThis.AsNoTracking()
                .Where(x => maSTNhanVien == "ALL" || x.MaST == maSTNhanVien)
                .OrderBy(x => x.MaST)
                .Select(x => new SieuThiThongKeDTO
                {
                    MaST = x.MaST,
                    TenST = x.TenST
                })
                .ToListAsync();

            var danhSachPOS = await _context.POS.AsNoTracking()
                .Where(x => maSTNhanVien == "ALL" || x.MaST == maSTNhanVien)
                .OrderBy(x => x.MaST)
                .ThenBy(x => x.MaPOS)
                .Select(x => new POSThongKeDTO
                {
                    MaST = x.MaST,
                    MaPOS = x.MaPOS,
                    TenPOS = x.TenPOS
                })
                .ToListAsync();

            return new KhoiTaoThongKeDoanhThuDTO
            {
                ChoPhepTatCaSieuThi = maSTNhanVien == "ALL",
                DanhSachSieuThi = danhSachSieuThi,
                DanhSachPOS = danhSachPOS,
                BoLocMacDinh = new BoLocThongKeDoanhThuDTO
                {
                    MaST = maSTNhanVien,
                    MaPOS = "ALL",
                    ThongKeTheo = "NGAY",
                    ThoiGian = "THANGNAY",
                    TuNgay = new DateTime(homNay.Year, homNay.Month, 1),
                    DenNgay = new DateTime(homNay.Year, homNay.Month, 1).AddMonths(1).AddDays(-1)
                }
            };
        }

        // 2.4. API khởi tạo bộ lọc
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> KhoiTaoBoLoc()
        {
            if (!CoQuyenThongKeDoanhThu())
                return StatusCode(403);

            return Json(await KhoiTaoDuLieuAsync());
        }

        // 2.5. API lấy danh sách POS theo siêu thị
        [HttpGet]
        public async Task<IActionResult> LayDanhSachPOS(string maST = "ALL")
        {
            if (!CoQuyenThongKeDoanhThu())
                return StatusCode(403);

            var maSTNhanVien = HttpContext.Session.GetString("MaST") ?? "";

            if (maSTNhanVien != "ALL")
            {
                if (maST != "ALL" && maST != maSTNhanVien)
                    return StatusCode(403);

                maST = maSTNhanVien;
            }

            var danhSach = await _context.POS.AsNoTracking()
                .Where(x => maST == "ALL" || x.MaST == maST)
                .OrderBy(x => x.MaST)
                .ThenBy(x => x.MaPOS)
                .Select(x => new POSThongKeDTO
                {
                    MaST = x.MaST,
                    MaPOS = x.MaPOS,
                    TenPOS = x.TenPOS
                })
                .ToListAsync();

            return Json(new
            {
                ThanhCong = true,
                DanhSachPOS = danhSach
            });
        }

        // 2.6. Kiểm tra bộ lọc thống kê doanh thu
        private async Task<string> KiemTraBoLocAsync(BoLocThongKeDoanhThuDTO boLoc)
        {
            var maSTNhanVien = HttpContext.Session.GetString("MaST") ?? "";

            boLoc.MaST = string.IsNullOrWhiteSpace(boLoc.MaST) ? "ALL" : boLoc.MaST.Trim();
            boLoc.MaPOS = string.IsNullOrWhiteSpace(boLoc.MaPOS) ? "ALL" : boLoc.MaPOS.Trim();
            boLoc.ThongKeTheo = boLoc.ThongKeTheo?.Trim().ToUpperInvariant() ?? "NGAY";
            boLoc.ThoiGian = boLoc.ThoiGian?.Trim().ToUpperInvariant() ?? "";

            if (string.IsNullOrEmpty(maSTNhanVien))
                return "Không xác định được phạm vi siêu thị.";

            if (maSTNhanVien != "ALL")
            {
                if (boLoc.MaST != "ALL" && boLoc.MaST != maSTNhanVien)
                    return "Bạn không có quyền xem thống kê của siêu thị này.";

                boLoc.MaST = maSTNhanVien;
            }

            if (boLoc.MaST != "ALL" &&
                !await _context.SieuThis.AnyAsync(x => x.MaST == boLoc.MaST))
            {
                return "Siêu thị không tồn tại.";
            }

            if (boLoc.MaPOS != "ALL")
            {
                if (boLoc.MaST == "ALL")
                    return "Vui lòng chọn siêu thị trước khi chọn thiết bị POS.";

                if (!await _context.POS.AnyAsync(x => x.MaST == boLoc.MaST && x.MaPOS == boLoc.MaPOS))
                    return "Thiết bị POS không tồn tại trong siêu thị đã chọn.";
            }

            if (boLoc.ThongKeTheo is not ("NGAY" or "THANG" or "QUY" or "NAM"))
                return "Cách thống kê không hợp lệ.";

            if (string.IsNullOrWhiteSpace(boLoc.ThoiGian))
                boLoc.ThoiGian = LayThoiGianMacDinh(boLoc.ThongKeTheo);

            if (!LayDanhSachThoiGian(boLoc.ThongKeTheo).Contains(boLoc.ThoiGian))
                return "Thời gian không phù hợp với cách thống kê.";

            if (boLoc.ThoiGian == "TUYCHON")
            {
                if (boLoc.TuNgay == default || boLoc.DenNgay == default)
                    return "Vui lòng nhập đầy đủ Từ ngày và Đến ngày.";

                if (boLoc.TuNgay.Date > boLoc.DenNgay.Date)
                    return "Từ ngày không được lớn hơn Đến ngày.";
            }

            return "";
        }

        // 2.7. API xác định thời gian bộ lọc
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> LayKhoangThoiGian(
            string thongKeTheo = "NGAY", string thoiGian = "",
            string maST = "ALL", string maPOS = "ALL",
            DateTime? tuNgay = null, DateTime? denNgay = null)
        {
            if (!CoQuyenThongKeDoanhThu())
                return StatusCode(403);

            var boLoc = new BoLocThongKeDoanhThuDTO
            {
                MaST = maST,
                MaPOS = maPOS,
                ThongKeTheo = thongKeTheo,
                ThoiGian = thoiGian,
                TuNgay = tuNgay ?? default,
                DenNgay = denNgay ?? default
            };

            var loi = await KiemTraBoLocAsync(boLoc);

            if (!string.IsNullOrEmpty(loi))
                return BadRequest(new { ThanhCong = false, ThongBao = loi });

            var (tuNgayKetQua, denNgayKetQua) = await XacDinhKhoangThoiGianAsync(
                boLoc.ThoiGian, boLoc.MaST, boLoc.MaPOS, boLoc.TuNgay, boLoc.DenNgay);

            return Json(new
            {
                ThanhCong = true,
                boLoc.ThongKeTheo,
                boLoc.ThoiGian,
                DanhSachThoiGian = LayDanhSachThoiGian(boLoc.ThongKeTheo),
                TuNgay = tuNgayKetQua.ToString("yyyy-MM-dd"),
                DenNgay = denNgayKetQua.ToString("yyyy-MM-dd")
            });
        }

        // 2.8. API lấy dữ liệu thống kê doanh thu
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> LayDuLieuDoanhThu(
            string maST = "ALL", string maPOS = "ALL",
            string thongKeTheo = "NGAY", string thoiGian = "THANGNAY",
            DateTime? tuNgay = null, DateTime? denNgay = null)
        {
            if (!CoQuyenThongKeDoanhThu())
                return StatusCode(403);

            if (!ModelState.IsValid)
                return BadRequest(new
                {
                    ThanhCong = false,
                    ThongBao = "Thông tin bộ lọc không hợp lệ."
                });

            var boLoc = new BoLocThongKeDoanhThuDTO
            {
                MaST = maST,
                MaPOS = maPOS,
                ThongKeTheo = thongKeTheo,
                ThoiGian = thoiGian,
                TuNgay = tuNgay ?? default,
                DenNgay = denNgay ?? default
            };

            var loi = await KiemTraBoLocAsync(boLoc);

            if (!string.IsNullOrEmpty(loi))
                return BadRequest(new { ThanhCong = false, ThongBao = loi });

            var (tuNgayKetQua, denNgayKetQua) = await XacDinhKhoangThoiGianAsync(
                boLoc.ThoiGian, boLoc.MaST, boLoc.MaPOS, boLoc.TuNgay, boLoc.DenNgay);

            boLoc.TuNgay = DateTime.SpecifyKind(tuNgayKetQua.Date, DateTimeKind.Unspecified);
            boLoc.DenNgay = DateTime.SpecifyKind(denNgayKetQua.Date, DateTimeKind.Unspecified);

            if (boLoc.TuNgay > boLoc.DenNgay)
                return BadRequest(new
                {
                    ThanhCong = false,
                    ThongBao = "Khoảng thời gian không hợp lệ."
                });

            if (boLoc.DenNgay.Year >= 9999)
                return BadRequest(new
                {
                    ThanhCong = false,
                    ThongBao = "Ngày kết thúc vượt quá phạm vi hỗ trợ."
                });

            var ketQua = await TaoBaoCaoDoanhThuAsync(boLoc);

            // Lưu kết quả để xuất Excel và in đúng dữ liệu đang hiển thị
            LuuBaoCao(LoaiBaoCaoDoanhThu, ketQua);

            return Json(ketQua);
        }

        // 2.9. Tương thích với API đang sử dụng trên View hiện tại
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public Task<IActionResult> LayDuLieuThongKe(
            string maST = "ALL", string maPOS = "ALL",
            string thongKeTheo = "NGAY", string thoiGian = "THANGNAY",
            DateTime? tuNgay = null, DateTime? denNgay = null)
        {
            return LayDuLieuDoanhThu(maST, maPOS, thongKeTheo, thoiGian, tuNgay, denNgay);
        }

        // 2.10. Tạo báo cáo thống kê doanh thu
        private async Task<ThongKeDoanhThuDTO> TaoBaoCaoDoanhThuAsync(BoLocThongKeDoanhThuDTO boLoc)
        {
            var thoiGianThongKe = LayThoiGianVietNam();
            var ngayBatDau = boLoc.TuNgay.Date;
            var ngayKetThuc = boLoc.DenNgay.Date;
            var ngayKetThucLoaiTru = ngayKetThuc.AddDays(1);

            // 2.10.1. Xác định phạm vi ca bán hàng
            var caBanHang = _context.CaBanHangs.AsNoTracking()
                .Where(x => (boLoc.MaST == "ALL" || x.MaST == boLoc.MaST)
                    && (boLoc.MaPOS == "ALL" || x.MaPOS == boLoc.MaPOS));

            // 2.10.2. Lấy hóa đơn đã thanh toán
            var hoaDon = from hd in _context.HoaDons.AsNoTracking()
                         join ca in caBanHang on hd.MaCa equals ca.MaCa
                         where hd.NgayLap >= ngayBatDau
                            && hd.NgayLap < ngayKetThucLoaiTru
                            && hd.NgayLap <= thoiGianThongKe
                            && (hd.TrangThai == 1 || hd.TrangThai == 2 || hd.TrangThai == 3)
                         select new
                         {
                             hd.MaHD,
                             hd.NgayLap,
                             hd.TongTienTruocThue,
                             hd.TongTienThue,
                             hd.TongTienThanhToan,
                             hd.TienThua
                         };

            // 2.10.3. Lấy phiếu trả hàng
            var traHang = from th in _context.TraHangs.AsNoTracking()
                          join ca in caBanHang on th.MaCa equals ca.MaCa
                          where th.NgayTra >= ngayBatDau
                             && th.NgayTra < ngayKetThucLoaiTru
                             && th.NgayTra <= thoiGianThongKe
                          select new
                          {
                              th.MaTH,
                              th.NgayTra,
                              th.TongTienTra,
                              th.TongTienTruocThue,
                              th.TongTienThue
                          };

            // 2.10.4. Tổng hợp bán hàng
            var tongHopBanHang = await hoaDon
                .GroupBy(x => 1)
                .Select(g => new TongHopBanHangDTO
                {
                    TongTienBanHang = g.Sum(x => (decimal?)x.TongTienThanhToan - (decimal?)x.TienThua) ?? 0,
                    TienTruocThue = g.Sum(x => (decimal?)x.TongTienTruocThue) ?? 0,
                    TienThue = g.Sum(x => (decimal?)x.TongTienThue) ?? 0,
                    SoDonHang = g.Count()
                })
                .FirstOrDefaultAsync();

            var banHang = tongHopBanHang ?? new TongHopBanHangDTO();

            // 2.10.5. Tổng hợp trả hàng
            var tongHopTraHang = await traHang
                .GroupBy(x => 1)
                .Select(g => new TongHopTraHangDTO
                {
                    TongTienTraHang = g.Sum(x => (decimal?)x.TongTienTra) ?? 0,
                    TienTruocThue = g.Sum(x => (decimal?)x.TongTienTruocThue) ?? 0,
                    TienThue = g.Sum(x => (decimal?)x.TongTienThue) ?? 0,
                    SoPhieuTraHang = g.Count()
                })
                .FirstOrDefaultAsync();

            var thongKeTraHang = tongHopTraHang ?? new TongHopTraHangDTO();

            // 2.10.6. Tổng hợp doanh thu
            var doanhThu = new TongHopDoanhThuDTO
            {
                DoanhThuThuan = banHang.TongTienBanHang - thongKeTraHang.TongTienTraHang,
                DoanhThuTruocThue = banHang.TienTruocThue - thongKeTraHang.TienTruocThue,
                TienThue = banHang.TienThue - thongKeTraHang.TienThue,
                GiaTriDonHangTrungBinh = banHang.SoDonHang > 0
                    ? banHang.TongTienBanHang / banHang.SoDonHang
                    : 0
            };

            // 2.10.7. Chi tiết tiền thuế bán hàng
            var chiTietThueBanHang = await (
                from ct in _context.ChiTietHoaDons.AsNoTracking()
                join hd in hoaDon on ct.MaHD equals hd.MaHD
                group ct by ct.ThueSuat into g
                select new
                {
                    ThueSuat = (decimal?)g.Key ?? 0,
                    TienThue = g.Sum(x => (decimal?)x.TienThue) ?? 0
                }
            ).ToListAsync();

            // 2.10.8. Chi tiết tiền thuế trả hàng
            var chiTietThueTraHang = await (
                from ct in _context.ChiTietTraHangs.AsNoTracking()
                join th in traHang on ct.MaTH equals th.MaTH
                group ct by ct.ThueSuat into g
                select new
                {
                    ThueSuat = (decimal?)g.Key ?? 0,
                    TienThue = g.Sum(x => (decimal?)x.ThanhTienTra
                        - (decimal?)x.SoLuongTra * (decimal?)x.DonGiaTra) ?? 0
                }
            ).ToListAsync();

            // 2.10.9. Lấy danh mục thuế
            var danhMucThue = await _context.Thues.AsNoTracking()
                .Select(x => new
                {
                    ThueSuat = (decimal?)x.ThueSuat ?? 0,
                    x.TenThue
                })
                .ToListAsync();

            var danhSachThueSuat = chiTietThueBanHang.Select(x => x.ThueSuat)
                .Union(chiTietThueTraHang.Select(x => x.ThueSuat))
                .OrderBy(x => x)
                .ToList();

            // 2.10.10. Tổng hợp từng loại thuế
            foreach (var thueSuat in danhSachThueSuat)
            {
                var danhSachTenThue = danhMucThue
                    .Where(x => x.ThueSuat == thueSuat)
                    .Select(x => x.TenThue)
                    .Distinct()
                    .ToList();

                var tenThue = danhSachTenThue.Count == 1
                    ? danhSachTenThue[0]
                    : $"Thuế suất {thueSuat:0.##}%";

                var tienThueBanHang = chiTietThueBanHang
                    .Where(x => x.ThueSuat == thueSuat)
                    .Sum(x => x.TienThue);

                var tienThueTraHang = chiTietThueTraHang
                    .Where(x => x.ThueSuat == thueSuat)
                    .Sum(x => x.TienThue);

                var chiTietThue = new ChiTietThueThongKeDTO
                {
                    TenThue = tenThue,
                    ThueSuat = thueSuat,
                    TienThueBanHang = tienThueBanHang,
                    TienThueTraHang = tienThueTraHang
                };

                doanhThu.ChiTietThue.Add(chiTietThue);

                if (chiTietThueBanHang.Any(x => x.ThueSuat == thueSuat))
                    banHang.ChiTietThue.Add(chiTietThue);

                if (chiTietThueTraHang.Any(x => x.ThueSuat == thueSuat))
                    thongKeTraHang.ChiTietThue.Add(chiTietThue);
            }

            // 2.10.11. Thống kê bán hàng theo ngày
            var banHangTheoNgay = await hoaDon
                .Where(x => x.NgayLap.HasValue)
                .GroupBy(x => x.NgayLap!.Value.Date)
                .Select(g => new
                {
                    Ngay = g.Key,
                    SoDonHang = g.Count(),
                    TienBanHang = g.Sum(x => (decimal?)x.TongTienThanhToan - (decimal?)x.TienThua) ?? 0,
                    TienTruocThue = g.Sum(x => (decimal?)x.TongTienTruocThue) ?? 0,
                    TienThue = g.Sum(x => (decimal?)x.TongTienThue) ?? 0
                })
                .ToListAsync();

            // 2.10.12. Thống kê trả hàng theo ngày
            var traHangTheoNgay = await traHang
                .Where(x => x.NgayTra.HasValue)
                .GroupBy(x => x.NgayTra!.Value.Date)
                .Select(g => new
                {
                    Ngay = g.Key,
                    SoPhieuTraHang = g.Count(),
                    TienTraHang = g.Sum(x => (decimal?)x.TongTienTra) ?? 0,
                    TienTruocThue = g.Sum(x => (decimal?)x.TongTienTruocThue) ?? 0,
                    TienThue = g.Sum(x => (decimal?)x.TongTienThue) ?? 0
                })
                .ToListAsync();

            // 2.10.13. Tổng hợp bán hàng theo kỳ
            var banHangTheoKy = banHangTheoNgay
                .GroupBy(x => LayNgayDauKy(x.Ngay, boLoc.ThongKeTheo))
                .ToDictionary(g => g.Key, g => new
                {
                    SoDonHang = g.Sum(x => x.SoDonHang),
                    TienBanHang = g.Sum(x => x.TienBanHang),
                    TienTruocThue = g.Sum(x => x.TienTruocThue),
                    TienThue = g.Sum(x => x.TienThue)
                });

            // 2.10.14. Tổng hợp trả hàng theo kỳ
            var traHangTheoKy = traHangTheoNgay
                .GroupBy(x => LayNgayDauKy(x.Ngay, boLoc.ThongKeTheo))
                .ToDictionary(g => g.Key, g => new
                {
                    SoPhieuTraHang = g.Sum(x => x.SoPhieuTraHang),
                    TienTraHang = g.Sum(x => x.TienTraHang),
                    TienTruocThue = g.Sum(x => x.TienTruocThue),
                    TienThue = g.Sum(x => x.TienThue)
                });

            // 2.10.15. Tạo danh sách thống kê chi tiết
            List<ChiTietThongKeDoanhThuDTO> chiTietThongKe = [];

            var ngayCuoiHienThi = ngayKetThuc < thoiGianThongKe.Date
                ? ngayKetThuc
                : thoiGianThongKe.Date;

            var ngayDauKy = LayNgayDauKy(ngayBatDau, boLoc.ThongKeTheo);

            while (ngayBatDau <= ngayCuoiHienThi && ngayDauKy <= ngayCuoiHienThi)
            {
                var ngayDauKyTiepTheo = LayNgayDauKyTiepTheo(ngayDauKy, boLoc.ThongKeTheo);
                var ngayCuoiKy = ngayDauKyTiepTheo.AddDays(-1);

                banHangTheoKy.TryGetValue(ngayDauKy, out var banHangKy);
                traHangTheoKy.TryGetValue(ngayDauKy, out var traHangKy);

                chiTietThongKe.Add(new ChiTietThongKeDoanhThuDTO
                {
                    KyThongKe = LayTenKyThongKe(ngayDauKy, boLoc.ThongKeTheo),
                    TuNgay = ngayDauKy < ngayBatDau ? ngayBatDau : ngayDauKy,
                    DenNgay = ngayCuoiKy > ngayCuoiHienThi ? ngayCuoiHienThi : ngayCuoiKy,

                    SoDonHang = banHangKy?.SoDonHang ?? 0,
                    SoPhieuTraHang = traHangKy?.SoPhieuTraHang ?? 0,

                    TienBanHang = banHangKy?.TienBanHang ?? 0,
                    TienBanHangTruocThue = banHangKy?.TienTruocThue ?? 0,
                    TienThueBanHang = banHangKy?.TienThue ?? 0,

                    TienTraHang = traHangKy?.TienTraHang ?? 0,
                    TienTraHangTruocThue = traHangKy?.TienTruocThue ?? 0,
                    TienThueTraHang = traHangKy?.TienThue ?? 0
                });

                ngayDauKy = ngayDauKyTiepTheo;
            }

            // 2.10.16. Tạo dòng tổng cộng
            var tongCong = new ChiTietThongKeDoanhThuDTO
            {
                KyThongKe = "TỔNG CỘNG",
                TuNgay = ngayBatDau,
                DenNgay = ngayKetThuc,

                SoDonHang = banHang.SoDonHang,
                SoPhieuTraHang = thongKeTraHang.SoPhieuTraHang,

                TienBanHang = banHang.TongTienBanHang,
                TienBanHangTruocThue = banHang.TienTruocThue,
                TienThueBanHang = banHang.TienThue,

                TienTraHang = thongKeTraHang.TongTienTraHang,
                TienTraHangTruocThue = thongKeTraHang.TienTruocThue,
                TienThueTraHang = thongKeTraHang.TienThue
            };

            // 2.10.17. Lấy thông tin báo cáo
            var tenSieuThi = await LayTenSieuThiAsync(boLoc.MaST);
            var tenPOS = await LayTenPOSAsync(boLoc.MaST, boLoc.MaPOS);
            var nguoiLapBaoCao = await LayNguoiLapBaoCaoAsync();

            var coDuLieu = banHang.SoDonHang > 0 || thongKeTraHang.SoPhieuTraHang > 0;

            // 2.10.18. Trả về kết quả báo cáo
            return new ThongKeDoanhThuDTO
            {
                ThanhCong = true,
                ThongBao = coDuLieu
                    ? "Đã tải dữ liệu thống kê."
                    : "Không có giao dịch phát sinh trong kỳ thống kê.",

                TenSieuThi = tenSieuThi,
                TenPOS = tenPOS,
                NguoiLapBaoCao = nguoiLapBaoCao,
                ThoiGianThongKe = thoiGianThongKe,

                BoLoc = boLoc,
                DoanhThu = doanhThu,
                BanHang = banHang,
                TraHang = thongKeTraHang,
                ChiTiet = chiTietThongKe,
                TongCong = tongCong
            };
        }

        // 2.11. Kiểm tra thời điểm của báo cáo đang hiển thị
        private static bool KiemTraThoiGianBaoCao(ThongKeDoanhThuDTO baoCao, DateTime? thoiGianThongKe)
        {
            return thoiGianThongKe.HasValue
                && baoCao.ThoiGianThongKe.Ticks == thoiGianThongKe.GetValueOrDefault().Ticks;
        }

        // 2.12. Xuất Excel báo cáo thống kê doanh thu
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult XuatExcelDoanhThu(DateTime? thoiGianThongKe = null)
        {
            if (!CoQuyenThongKeDoanhThu())
                return StatusCode(403);

            var baoCao = LayBaoCaoDaLuu<ThongKeDoanhThuDTO>(LoaiBaoCaoDoanhThu);

            if (baoCao == null)
                return BadRequest("Vui lòng xem thống kê trước khi xuất Excel.");

            if (!CoQuyenSieuThi(baoCao.BoLoc.MaST))
                return StatusCode(403);

            if (!KiemTraThoiGianBaoCao(baoCao, thoiGianThongKe))
                return BadRequest("Dữ liệu thống kê đã thay đổi. Vui lòng xem lại thống kê.");

            var noiDung = XuatBaoCaoService.XuatExcel(baoCao);
            var tenFile = XuatBaoCaoService.LayTenFile(baoCao, "xlsx");

            return File(noiDung,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                tenFile);
        }

        // 2.13. Hiển thị trang xem trước và in báo cáo doanh thu
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> InBaoCaoDoanhThu(DateTime? thoiGianThongKe = null)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            if (!CoQuyenThongKeDoanhThu())
            {
                HttpContext.Session.SetString("ShowDirectLinkError", "true");
                return RedirectToAction("Profile", "Account");
            }

            var baoCao = LayBaoCaoDaLuu<ThongKeDoanhThuDTO>(LoaiBaoCaoDoanhThu);

            if (baoCao == null)
                return BadRequest("Vui lòng xem thống kê trước khi in báo cáo.");

            if (!CoQuyenSieuThi(baoCao.BoLoc.MaST))
                return StatusCode(403);

            if (!KiemTraThoiGianBaoCao(baoCao, thoiGianThongKe))
                return BadRequest("Dữ liệu thống kê đã thay đổi. Vui lòng xem lại thống kê.");

            // Lấy thông tin liên hệ của siêu thị để hiển thị trên bản in.
            if (baoCao.BoLoc.MaST != "ALL")
            {
                var sieuThi = await _context.SieuThis.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.MaST == baoCao.BoLoc.MaST);

                ViewBag.DienThoaiSieuThi = sieuThi?.SoDT;
                ViewBag.DiaChiSieuThi = sieuThi?.DiaChi;
            }

            return View("PrintDoanhThu", baoCao);
        }

        #endregion

        #region 3. THỐNG KÊ TRẢ HÀNG

        [HttpGet]
        public async Task<IActionResult> TraHang(string? maST, string? maPOS, DateTime? tuNgay, DateTime? denNgay,
            string thongKeTheo = "NGAY", string? thoiGian = null)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            if (!CoQuyenThongKe("WEB_TK_TRAHANG"))
            {
                HttpContext.Session.SetString("ShowDirectLinkError", "true");
                return RedirectToAction("Profile", "Account");
            }

            var baoCao = new ThongKeTraHangDTO { KhoiTao = await KhoiTaoDuLieuAsync() };
            foreach (var ma in LayDanhSachThoiGian("NGAY").Union(LayDanhSachThoiGian("THANG")))
            {
                if (ma == "TUYCHON") continue;
                var (tuNgayKhoang, denNgayKhoang) = await XacDinhKhoangThoiGianAsync(ma, "ALL", "ALL");
                baoCao.KhoangNgay[ma] = [tuNgayKhoang.ToString("yyyy-MM-dd"), denNgayKhoang.ToString("yyyy-MM-dd")];
            }
            var boLoc = baoCao.KhoiTao.BoLocMacDinh;
            boLoc.MaST = maST ?? boLoc.MaST;
            boLoc.MaPOS = maPOS ?? "ALL";
            // Tuần dùng cùng khoảng chọn nhanh với ngày.
            boLoc.ThongKeTheo = thongKeTheo == "TUAN" ? "NGAY" : thongKeTheo;
            boLoc.ThoiGian = thoiGian ?? (tuNgay.HasValue || denNgay.HasValue ? "TUYCHON" : "THANGNAY");

            if (!ModelState.IsValid || Request.Query.ContainsKey("tuNgay") && tuNgay == null
                || Request.Query.ContainsKey("denNgay") && denNgay == null)
            {
                baoCao.Loi = "Vui lòng nhập ngày hợp lệ.";
                return View(baoCao);
            }

            boLoc.TuNgay = tuNgay?.Date ?? boLoc.TuNgay;
            boLoc.DenNgay = denNgay?.Date ?? boLoc.DenNgay;
            if (thongKeTheo is not ("NGAY" or "TUAN" or "THANG"))
                baoCao.Loi = "Cách thống kê không hợp lệ.";
            else if (thoiGian == "TUYCHON" && (tuNgay == null || denNgay == null))
                baoCao.Loi = "Vui lòng nhập đủ hai ngày.";
            else
                baoCao.Loi = await KiemTraBoLocAsync(boLoc);

            boLoc.ThongKeTheo = thongKeTheo;
            if (baoCao.Loi != "")
                return View(baoCao);

            (boLoc.TuNgay, boLoc.DenNgay) = await XacDinhKhoangThoiGianAsync(
                boLoc.ThoiGian, boLoc.MaST, boLoc.MaPOS, boLoc.TuNgay, boLoc.DenNgay);

            // Lọc theo ca thực hiện trả hàng và tính đến thời điểm xem báo cáo.
            var hienTai = LayThoiGianVietNam();
            var tu = DateTime.SpecifyKind(boLoc.TuNgay, DateTimeKind.Unspecified);
            var den = boLoc.DenNgay >= hienTai.Date ? hienTai.Date.AddDays(1)
                : DateTime.SpecifyKind(boLoc.DenNgay.AddDays(1), DateTimeKind.Unspecified);
            var phieuTra = from th in _context.TraHangs.AsNoTracking()
                           join ca in _context.CaBanHangs on th.MaCa equals ca.MaCa
                           where (boLoc.MaST == "ALL" || ca.MaST == boLoc.MaST)
                              && (boLoc.MaPOS == "ALL" || ca.MaPOS == boLoc.MaPOS)
                              && th.NgayTra >= tu && th.NgayTra < den && th.NgayTra <= hienTai
                           select th;

            // Cộng số lượng từ chi tiết, chỉ tính tiền hoàn một lần cho mỗi phiếu.
            var soLuongTheoNgay = await (
                from ct in _context.ChiTietTraHangs.AsNoTracking()
                join th in phieuTra on ct.MaTH equals th.MaTH
                group ct by th.NgayTra!.Value.Date into g
                select new
                {
                    Ngay = g.Key,
                    SoLuong = g.Sum(x => (long)x.SoLuongTra)
                }
            ).ToDictionaryAsync(x => x.Ngay, x => x.SoLuong);

            baoCao.TheoNgay = await phieuTra
                .GroupBy(th => th.NgayTra!.Value.Date)
                .Select(g => new TraHangTheoNgayDTO
                {
                    NgayTra = g.Key,
                    SoPhieuTraHang = g.Count(),
                    TienTruocThue = g.Sum(th => th.TongTienTruocThue ?? 0),
                    TienThue = g.Sum(th => th.TongTienThue ?? 0),
                    TongTienTraHang = g.Sum(th => th.TongTienTra ?? 0)
                })
                .OrderByDescending(x => x.NgayTra)
                .ToListAsync();

            foreach (var dong in baoCao.TheoNgay)
                dong.SoLuongTra = soLuongTheoNgay.GetValueOrDefault(dong.NgayTra);

            baoCao.ThoiGianThongKe = hienTai;
            baoCao.TheoKy =
            [
                .. baoCao.TheoNgay
                    .GroupBy(x => thongKeTheo == "TUAN" ? LayNgayDauTuan(x.NgayTra)
                        : LayNgayDauKy(x.NgayTra, thongKeTheo))
                    .Select(nhom => CongTraHang(nhom, LayTenKyThongKe(nhom.Key, thongKeTheo)))
            ];
            baoCao.TongCong = CongTraHang(baoCao.TheoKy, "Tổng cộng");

            // Chỉ lưu các dòng hiển thị và bộ lọc của lần xem này.
            LuuBaoCao("TRAHANG", new ThongKeTraHangDTO
            {
                KhoiTao = new() { BoLocMacDinh = boLoc },
                ThoiGianThongKe = hienTai,
                TheoKy = baoCao.TheoKy,
                TongCong = baoCao.TongCong
            });
            return View(baoCao);
        }

        private static TraHangTheoNgayDTO CongTraHang(IEnumerable<TraHangTheoNgayDTO> danhSach, string ky)
        {
            return new TraHangTheoNgayDTO
            {
                KyThongKe = ky,
                SoPhieuTraHang = danhSach.Sum(x => x.SoPhieuTraHang),
                SoLuongTra = danhSach.Sum(x => x.SoLuongTra),
                TienTruocThue = danhSach.Sum(x => x.TienTruocThue),
                TienThue = danhSach.Sum(x => x.TienThue),
                TongTienTraHang = danhSach.Sum(x => x.TongTienTraHang)
            };
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult XuatExcelTraHang(long thoiGianThongKe)
        {
            if (!CoQuyenThongKe("WEB_TK_TRAHANG"))
                return StatusCode(403);

            var baoCao = LayBaoCaoDaLuu<ThongKeTraHangDTO>("TRAHANG");
            if (baoCao == null || baoCao.ThoiGianThongKe.Ticks != thoiGianThongKe)
                return BadRequest("Dữ liệu đã thay đổi. Vui lòng xem lại thống kê.");
            if (!CoQuyenSieuThi(baoCao.KhoiTao.BoLocMacDinh.MaST))
                return StatusCode(403);

            return File(XuatBaoCaoService.XuatExcelTraHang(baoCao),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"ThongKeTraHang_{baoCao.ThoiGianThongKe:yyyyMMdd_HHmmss}.xlsx");
        }

        // Hiển thị trang xem trước và in báo cáo trả hàng
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> InBaoCaoTraHang(long thoiGianThongKe)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("MaNV")))
                return RedirectToAction("Login", "Account");

            if (!CoQuyenThongKe("WEB_TK_TRAHANG"))
            {
                HttpContext.Session.SetString("ShowDirectLinkError", "true");
                return RedirectToAction("Profile", "Account");
            }

            var baoCao = LayBaoCaoDaLuu<ThongKeTraHangDTO>("TRAHANG");
            if (baoCao == null || baoCao.ThoiGianThongKe.Ticks != thoiGianThongKe)
                return BadRequest("Dữ liệu thống kê đã thay đổi. Vui lòng xem lại thống kê.");

            var boLoc = baoCao.KhoiTao.BoLocMacDinh;
            if (!CoQuyenSieuThi(boLoc.MaST))
                return StatusCode(403);

            ViewBag.TenSieuThi = await LayTenSieuThiAsync(boLoc.MaST);
            ViewBag.TenPOS = await LayTenPOSAsync(boLoc.MaST, boLoc.MaPOS);
            ViewBag.NguoiLapBaoCao = await LayNguoiLapBaoCaoAsync();

            if (boLoc.MaST != "ALL")
            {
                var sieuThi = await _context.SieuThis.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.MaST == boLoc.MaST);

                ViewBag.DienThoaiSieuThi = sieuThi?.SoDT;
                ViewBag.DiaChiSieuThi = sieuThi?.DiaChi;
            }

            return View("PrintTraHang", baoCao);
        }

        #endregion

        #region 4. THỐNG KÊ ĐƠN HÀNG THANH TOÁN ĐIỂM THƯỞNG

        // Bổ sung khi triển khai chức năng thống kê thanh toán điểm thưởng.

        #endregion

        #region 5. THỐNG KÊ ĐƠN HÀNG THEO KHÁCH HÀNG THÂN THIẾT

        // Bổ sung khi triển khai chức năng thống kê khách hàng thân thiết.

        #endregion
    }
}