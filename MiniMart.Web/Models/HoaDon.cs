using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models
{
    [Table("HOADON")]
    public class HoaDon
    {
        // ======================================================
        // 1. THÔNG TIN HÓA ĐƠN
        // ======================================================

        [Key]
        [Column("MaHD")]
        [Required(ErrorMessage = "Mã hóa đơn không được để trống.")]
        [StringLength(20)]
        [Display(Name = "Mã hóa đơn")]
        public string MaHD { get; set; } = string.Empty;

        // ======================================================
        // 2. THỜI GIAN
        // ======================================================

        [Column("NgayLap", TypeName = "timestamp without time zone")]
        [Display(Name = "Thời gian lập hóa đơn")]
        public DateTime? NgayLap { get; set; }

        [Column("NgayHoanThanh", TypeName = "timestamp without time zone")]
        [Display(Name = "Thời gian hoàn thành")]
        public DateTime? NgayHoanThanh { get; set; }

        // ======================================================
        // 3. THÔNG TIN THANH TOÁN
        // ======================================================

        [Column("TongTienTruocThue", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền trước thuế")]
        public decimal? TongTienTruocThue { get; set; } = 0;

        [Column("TongTienThue", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền thuế")]
        public decimal? TongTienThue { get; set; } = 0;

        // Giữ tên thuộc tính TongTien để tương thích với source hiện tại.
        // Tên cột thực tế trong PostgreSQL là TongTienDonHang.
        [Column("TongTienDonHang", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền đơn hàng")]
        public decimal? TongTien { get; set; } = 0;

        [Column("TongTienThanhToan", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền thanh toán")]
        public decimal? TongTienThanhToan { get; set; } = 0;

        [Column("TienThua", TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền thừa")]
        public decimal? TienThua { get; set; } = 0;

        // ======================================================
        // 4. THÔNG TIN GIAO HÀNG
        // ======================================================

        [Column("DiaChiGiaoHang")]
        [StringLength(250)]
        [Display(Name = "Địa chỉ giao hàng")]
        public string? DiaChiGiaoHang { get; set; }

        [Column("GhiChu", TypeName = "text")]
        [Display(Name = "Ghi chú")]
        public string? GhiChu { get; set; }

        // ======================================================
        // 5. TRẠNG THÁI HÓA ĐƠN
        // ======================================================

        // 0: Chưa thanh toán (COD)
        // 1: Hoàn thành
        // 2: Đã trả một phần
        // 3: Đã trả toàn bộ
        // 4: Đã hủy

        [Column("TrangThai")]
        [Range(0, 4)]
        [Display(Name = "Trạng thái")]
        public int TrangThai { get; set; } = 1;

        // ======================================================
        // 6. THÔNG TIN KHÁCH HÀNG
        // ======================================================

        [Column("MaKH")]
        [StringLength(20)]
        [Display(Name = "Mã khách hàng")]
        public string? MaKH { get; set; }

        // ======================================================
        // 7. THÔNG TIN CA BÁN HÀNG
        // ======================================================

        [Column("MaCa")]
        [Required]
        [StringLength(50)]
        [Display(Name = "Mã ca bán hàng")]
        public string MaCa { get; set; } = string.Empty;

        // ======================================================
        // 8. NAVIGATION PROPERTIES
        // ======================================================

        // Liên kết với bảng KHACHHANG
        [ForeignKey(nameof(MaKH))]
        public virtual KhachHang? KhachHangNavigation { get; set; }

        // Liên kết với bảng CABANHANG
        [ForeignKey(nameof(MaCa))]
        public CaBanHang? CaBanHangNavigation { get; set; }
    }
}