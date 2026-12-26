using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace MiniMart.Web.Models
{
    [Table("CABANHANG")]
    public class CaBanHang
    {
        // ======================================================
        // 1. THÔNG TIN CA BÁN HÀNG
        // ======================================================
        // Mã ca bán hàng - Khóa chính
        // Format: CA-MaST-MaPOS-ddMMyyyyHHmmss
        [Key]
        [MaxLength(50)]
        public string MaCa { get; set; } = string.Empty;
        // ======================================================
        // 2. THỜI GIAN MỞ VÀ ĐÓNG CA
        // ======================================================
        // Thời gian mở ca theo múi giờ GMT+7
        // Giá trị được xác định tại Server
        [Column(TypeName = "timestamp without time zone")]
        public DateTime ThoiGianMo { get; set; }
        // Thời gian đóng ca theo múi giờ GMT+7
        // NULL nếu ca chưa được đóng
        [Column(TypeName = "timestamp without time zone")]
        public DateTime? ThoiGianDong { get; set; }
        // ======================================================
        // 3. THÔNG TIN TIỀN TRONG CA
        // ======================================================
        // Tiền cuối ca
        [Column(TypeName = "decimal(18,2)")]
        public decimal TienCuoiCa { get; set; } = 0;
        // Tổng tiền bán hàng trong ca
        [Column(TypeName = "decimal(18,2)")]
        public decimal TongTienBan { get; set; } = 0;
        // ======================================================
        // 4. TRẠNG THÁI CA BÁN HÀNG
        // ======================================================
        // 0: Đã đóng ca
        // 1: Đang mở ca
        public int TrangThai { get; set; } = 1;
        // ======================================================
        // 5. THÔNG TIN NHÂN VIÊN
        // ======================================================
        // Mã nhân viên thực hiện mở ca
        [Required]
        [MaxLength(20)]
        public string MaNV { get; set; } = string.Empty;
        // ======================================================
        // 6. THÔNG TIN SIÊU THỊ VÀ MÁY POS
        // ======================================================
        // Mã siêu thị trực thuộc POS
        [Required]
        [MaxLength(20)]
        public string MaST { get; set; } = string.Empty;
        // Mã máy POS thực hiện mở ca
        [Required]
        [MaxLength(20)]
        public string MaPOS { get; set; } = string.Empty;
        // ======================================================
        // 7. NAVIGATION PROPERTIES
        // ======================================================
        // Liên kết với bảng SIEUTHI
        [ForeignKey(nameof(MaST))]
        public SieuThi? SieuThi { get; set; }
        // Liên kết với bảng NHANVIEN
        [ForeignKey(nameof(MaNV))]
        public virtual NhanVien? NhanVien { get; set; }
        // Danh sách tiền đầu ca và tiền bổ sung
        public virtual ICollection<TienDauCa> DanhSachTienDauCa { get; set; } = [];
    }
}