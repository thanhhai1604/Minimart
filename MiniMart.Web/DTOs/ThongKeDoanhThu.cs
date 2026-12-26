namespace MiniMart.Web.DTOs
{
    // 1. Bộ lọc thống kê
    public class BoLocThongKeDoanhThuDTO
    {
        public string MaST { get; set; } = "ALL";
        public string MaPOS { get; set; } = "ALL";
        public string ThongKeTheo { get; set; } = "NGAY";
        public string ThoiGian { get; set; } = "THANGNAY";
        public DateTime TuNgay { get; set; }
        public DateTime DenNgay { get; set; }
    }

    // 2. Danh sách siêu thị
    public class SieuThiThongKeDTO
    {
        public string MaST { get; set; } = "";
        public string TenST { get; set; } = "";
    }

    // 3. Danh sách thiết bị POS
    public class POSThongKeDTO
    {
        public string MaST { get; set; } = "";
        public string MaPOS { get; set; } = "";
        public string TenPOS { get; set; } = "";
    }

    // 4. Chi tiết tiền thuế
    public class ChiTietThueThongKeDTO
    {
        public string TenThue { get; set; } = "";
        public decimal ThueSuat { get; set; }
        public decimal TienThueBanHang { get; set; }
        public decimal TienThueTraHang { get; set; }
        public decimal TienThueDoanhThu => TienThueBanHang - TienThueTraHang;
    }

    // 5. Tổng hợp bán hàng
    public class TongHopBanHangDTO
    {
        public decimal TongTienBanHang { get; set; }
        public decimal TienTruocThue { get; set; }
        public decimal TienThue { get; set; }
        public int SoDonHang { get; set; }
        public List<ChiTietThueThongKeDTO> ChiTietThue { get; set; } = [];
    }

    // 6. Tổng hợp trả hàng
    public class TongHopTraHangDTO
    {
        public decimal TongTienTraHang { get; set; }
        public decimal TienTruocThue { get; set; }
        public decimal TienThue { get; set; }
        public int SoPhieuTraHang { get; set; }
        public List<ChiTietThueThongKeDTO> ChiTietThue { get; set; } = [];
    }

    // 7. Tổng hợp doanh thu
    public class TongHopDoanhThuDTO
    {
        public decimal DoanhThuThuan { get; set; }
        public decimal DoanhThuTruocThue { get; set; }
        public decimal TienThue { get; set; }
        public decimal GiaTriDonHangTrungBinh { get; set; }
        public List<ChiTietThueThongKeDTO> ChiTietThue { get; set; } = [];
    }

    // 8. Thống kê doanh thu theo từng kỳ
    public class ChiTietThongKeDoanhThuDTO
    {
        public string KyThongKe { get; set; } = "";
        public DateTime TuNgay { get; set; }
        public DateTime DenNgay { get; set; }

        public int SoDonHang { get; set; }
        public int SoPhieuTraHang { get; set; }

        public decimal TienBanHang { get; set; }
        public decimal TienBanHangTruocThue { get; set; }
        public decimal TienThueBanHang { get; set; }

        public decimal TienTraHang { get; set; }
        public decimal TienTraHangTruocThue { get; set; }
        public decimal TienThueTraHang { get; set; }

        public decimal DoanhThuTruocThue => TienBanHangTruocThue - TienTraHangTruocThue;
        public decimal TienThue => TienThueBanHang - TienThueTraHang;
        public decimal DoanhThuThuan => TienBanHang - TienTraHang;
    }

    // 9. Kết quả báo cáo thống kê
    public class ThongKeDoanhThuDTO
    {
        public bool ThanhCong { get; set; }
        public string ThongBao { get; set; } = "";

        public string TenSieuThi { get; set; } = "";
        public string TenPOS { get; set; } = "";
        public string NguoiLapBaoCao { get; set; } = "";

        public DateTime ThoiGianThongKe { get; set; }

        public BoLocThongKeDoanhThuDTO BoLoc { get; set; } = new();

        public TongHopDoanhThuDTO DoanhThu { get; set; } = new();
        public TongHopBanHangDTO BanHang { get; set; } = new();
        public TongHopTraHangDTO TraHang { get; set; } = new();

        public List<ChiTietThongKeDoanhThuDTO> ChiTiet { get; set; } = [];

        public ChiTietThongKeDoanhThuDTO TongCong { get; set; } = new();
    }

    // 10. Dữ liệu khởi tạo trang thống kê
    public class KhoiTaoThongKeDoanhThuDTO
    {
        public bool ChoPhepTatCaSieuThi { get; set; }

        public BoLocThongKeDoanhThuDTO BoLocMacDinh { get; set; } = new();

        public List<SieuThiThongKeDTO> DanhSachSieuThi { get; set; } = [];
        public List<POSThongKeDTO> DanhSachPOS { get; set; } = [];
    }
}