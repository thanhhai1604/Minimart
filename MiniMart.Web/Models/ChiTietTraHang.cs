using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models
{
    [Table("CHITIETTRAHANG")]
    public class ChiTietTraHang
    {
        // ======================================================
        // 1. THÔNG TIN ĐỊNH DANH
        // ======================================================

        // Mã phiếu trả hàng - Thành phần khóa chính
        [Key, Column("MaTH", Order = 0)]
        [Required]
        [StringLength(20)]
        public string MaTH { get; set; } = string.Empty;

        // Mã sản phẩm - Thành phần khóa chính
        [Key, Column("MaSP", Order = 1)]
        [Required]
        [StringLength(20)]
        public string MaSP { get; set; } = string.Empty;


        // ======================================================
        // 2. THÔNG TIN SẢN PHẨM TRẢ HÀNG
        // ======================================================

        // Số lượng sản phẩm khách hàng trả lại
        [Column("SoLuongTra")]
        [Display(Name = "Số lượng trả")]
        public int SoLuongTra { get; set; }

        // Đơn giá trả của sản phẩm
        [Column("DonGiaTra", TypeName = "decimal(18,2)")]
        [Display(Name = "Đơn giá trả")]
        public decimal DonGiaTra { get; set; }


        // ======================================================
        // 3. THÔNG TIN THUẾ
        // ======================================================

        // Thuế suất của sản phẩm được trả
        [Column("ThueSuat", TypeName = "decimal(5,2)")]
        [Display(Name = "Thuế suất")]
        public decimal? ThueSuat { get; set; } = 0;

        // Số tiền thuế của sản phẩm được trả
        [Column("TienThue", TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền thuế")]
        public decimal? TienThue { get; set; } = 0;


        // ======================================================
        // 4. THÀNH TIỀN TRẢ HÀNG
        // ======================================================

        // Thành tiền của dòng sản phẩm được trả
        [Column("ThanhTienTra", TypeName = "decimal(18,2)")]
        [Display(Name = "Thành tiền trả")]
        public decimal ThanhTienTra { get; set; }


        // ======================================================
        // 5. GHI CHÚ
        // ======================================================

        // Ghi chú riêng cho từng sản phẩm trả hàng
        [Column("GhiChu", TypeName = "text")]
        [Display(Name = "Ghi chú")]
        public string? GhiChu { get; set; }


        // ======================================================
        // 6. NAVIGATION PROPERTIES
        // ======================================================

        // Liên kết với bảng TRAHANG
        [ForeignKey(nameof(MaTH))]
        public TraHang? TraHangNavigation { get; set; }

        // Liên kết với bảng SANPHAM
        [ForeignKey(nameof(MaSP))]
        public SanPham? SanPhamNavigation { get; set; }
    }
}