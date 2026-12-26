namespace MiniMart.Web.DTOs
{
    public class ThongKeTraHangDTO
    {
        public KhoiTaoThongKeDoanhThuDTO KhoiTao { get; set; } = new();
        public List<TraHangTheoNgayDTO> TheoNgay { get; set; } = [];
        public DateTime ThoiGianThongKe { get; set; }
        public Dictionary<string, string[]> KhoangNgay { get; set; } = [];
        public List<TraHangTheoNgayDTO> TheoKy { get; set; } = [];
        public TraHangTheoNgayDTO TongCong { get; set; } = new();
        public decimal TrungBinh => TongCong.SoPhieuTraHang == 0 ? 0
            : TongCong.TongTienTraHang / TongCong.SoPhieuTraHang;
        public string TenCotKy => KhoiTao.BoLocMacDinh.ThongKeTheo switch
        {
            "TUAN" => "Tuần từ",
            "THANG" => "Tháng",
            _ => "Ngày"
        };
        public string Loi { get; set; } = "";
    }

    public class TraHangTheoNgayDTO : TongHopTraHangDTO
    {
        public string KyThongKe { get; set; } = "";
        public DateTime NgayTra { get; set; }
        public long SoLuongTra { get; set; }
    }
}
