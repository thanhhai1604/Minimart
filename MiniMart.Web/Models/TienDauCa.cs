using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace MiniMart.Web.Models
{
    [Table("TIENDAUCA")]
    public class TienDauCa
    {
        // ======================================================
        // 1. THÔNG TIN GIAO DỊCH TIỀN ĐẦU CA
        // ======================================================
        // Mã giao dịch - Khóa chính
        // Đầu ca: MaCa-DC-001
        // Bổ sung: MaCa-BS-001, MaCa-BS-002,...
        [Key]
        [MaxLength(57)]
        public string MaTDC { get; set; } = string.Empty;
        // Mã ca bán hàng
        [Required]
        [MaxLength(50)]
        public string MaCa { get; set; } = string.Empty;
        // ======================================================
        // 2. THÔNG TIN LOẠI GIAO DỊCH VÀ SỐ TIỀN
        // ======================================================
        // 0: Đầu ca
        // 1: Bổ sung
        public int Loai { get; set; } = 0;
        // Số tiền được cấp
        [Column(TypeName = "decimal(18,2)")]
        public decimal SoTien { get; set; } = 0;
        // ======================================================
        // 3. THÔNG TIN NHÂN VIÊN
        // ======================================================
        // Nhân viên cấp tiền
        // Khi mở ca: Chính nhân viên mở ca
        // Khi bổ sung: Nhân viên xác nhận cấp tiền
        [Required]
        [MaxLength(20)]
        public string MaNVCapTien { get; set; } = string.Empty;
        // Nhân viên nhận tiền
        [Required]
        [MaxLength(20)]
        public string MaNVNhanTien { get; set; } = string.Empty;
        // ======================================================
        // 4. THỜI GIAN VÀ GHI CHÚ
        // ======================================================
        // Thời gian thực hiện giao dịch theo múi giờ GMT+7
        [Column(TypeName = "timestamp without time zone")]
        public DateTime ThoiGian { get; set; }
        // Ghi chú giao dịch
        [Column(TypeName = "text")]
        public string? GhiChu { get; set; }
        // ======================================================
        // 5. TRẠNG THÁI VÀ THÔNG TIN HỦY TIỀN
        // ======================================================
        // 0: Đã hủy
        // 1: Hiệu lực
        public int TrangThai { get; set; } = 1;
        // Nhân viên xác nhận hủy tiền
        [MaxLength(20)]
        public string? MaNVHuy { get; set; }
        // Thời gian xác nhận hủy theo múi giờ GMT+7
        [Column(TypeName = "timestamp without time zone")]
        public DateTime? ThoiGianHuy { get; set; }
        // Lý do hủy giao dịch
        [Column(TypeName = "text")]
        public string? LyDoHuy { get; set; }
        // ======================================================
        // 6. NAVIGATION PROPERTIES
        // ======================================================
        // Liên kết với bảng CABANHANG
        [ForeignKey(nameof(MaCa))]
        public virtual CaBanHang? CaBanHang { get; set; }
        // Liên kết với nhân viên cấp tiền
        [ForeignKey(nameof(MaNVCapTien))]
        public virtual NhanVien? NhanVienCapTien { get; set; }
        // Liên kết với nhân viên nhận tiền
        [ForeignKey(nameof(MaNVNhanTien))]
        public virtual NhanVien? NhanVienNhanTien { get; set; }
        // Liên kết với nhân viên xác nhận hủy tiền
        [ForeignKey(nameof(MaNVHuy))]
        public virtual NhanVien? NhanVienHuy { get; set; }
    }
}