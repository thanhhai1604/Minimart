using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models
{
    [Table("CHITIETHOADON")]
    public class ChiTietHoaDon
    {
        // ======================================================
        // 1. THÔNG TIN ĐỊNH DANH
        // ======================================================

        // Mã hóa đơn - Thành phần khóa chính
        [Key, Column("MaHD", Order = 0)]
        [StringLength(20)]
        public string MaHD { get; set; } = string.Empty;

        // Mã sản phẩm - Thành phần khóa chính
        [Key, Column("MaSP", Order = 1)]
        [StringLength(20)]
        public string MaSP { get; set; } = string.Empty;


        // ======================================================
        // 2. THÔNG TIN SẢN PHẨM
        // ======================================================

        // Số lượng sản phẩm đã mua
        [Column("SoLuongMua")]
        public int SoLuong { get; set; }

        // Đơn giá bán tại thời điểm lập hóa đơn
        [Column("DonGiaBan", TypeName = "decimal(18,2)")]
        public decimal DonGia { get; set; }


        // ======================================================
        // 3. THÔNG TIN THUẾ
        // ======================================================

        // Thuế suất áp dụng tại thời điểm bán hàng
        [Column("ThueSuat", TypeName = "decimal(5,2)")]
        public decimal? ThueSuat { get; set; } = 0;

        // Số tiền thuế của sản phẩm
        [Column("TienThue", TypeName = "decimal(18,2)")]
        public decimal? TienThue { get; set; } = 0;


        // ======================================================
        // 4. THÀNH TIỀN
        // ======================================================

        // Thành tiền của dòng sản phẩm trong hóa đơn
        [Column("ThanhTien", TypeName = "decimal(18,2)")]
        public decimal ThanhTien { get; set; }


        // ======================================================
        // 5. TRẠNG THÁI
        // ======================================================

        // Trạng thái của chi tiết hóa đơn
        [Column("TrangThai")]
        public int TrangThai { get; set; } = 1;
    }
}