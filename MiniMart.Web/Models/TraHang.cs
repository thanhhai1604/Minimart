using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models
{
    [Table("TRAHANG")]
    public class TraHang
    {
        // ======================================================
        // 1. THÔNG TIN PHIẾU TRẢ HÀNG
        // ======================================================

        // Mã phiếu trả hàng - Khóa chính
        [Key]
        [Column("MaTH")]
        [Required]
        [StringLength(20)]
        [Display(Name = "Mã phiếu trả hàng")]
        public string MaTH { get; set; } = string.Empty;


        // ======================================================
        // 2. THỜI GIAN TRẢ HÀNG
        // ======================================================

        // Thời gian thực hiện trả hàng theo múi giờ GMT+7
        [Column("NgayTra", TypeName = "timestamp without time zone")]
        [Display(Name = "Ngày trả hàng")]
        public DateTime? NgayTra { get; set; }


        // ======================================================
        // 3. THÔNG TIN TIỀN TRẢ HÀNG
        // ======================================================

        // Tổng tiền trả hàng trước thuế
        [Column("TongTienTruocThue", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền trước thuế")]
        public decimal? TongTienTruocThue { get; set; } = 0;

        // Tổng tiền thuế của hàng được trả
        [Column("TongTienThue", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền thuế")]
        public decimal? TongTienThue { get; set; } = 0;

        // Tổng số tiền hoàn trả cho khách hàng
        [Column("TongTienTra", TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền trả hàng")]
        public decimal? TongTienTra { get; set; } = 0;


        // ======================================================
        // 4. THÔNG TIN NGHIỆP VỤ TRẢ HÀNG
        // ======================================================

        // Lý do khách hàng trả hàng
        [Column("LyDoTra", TypeName = "text")]
        [Display(Name = "Lý do trả hàng")]
        public string? LyDoTra { get; set; }

        // 0: Trả một phần
        // 2: Trả toàn bộ
        [Column("LoaiTraHang")]
        [Display(Name = "Loại trả hàng")]
        public int LoaiTraHang { get; set; } = 0;


        // ======================================================
        // 5. THÔNG TIN HÓA ĐƠN
        // ======================================================

        // Mã hóa đơn gốc được thực hiện trả hàng
        [Column("MaHD")]
        [Required]
        [StringLength(20)]
        [Display(Name = "Mã hóa đơn")]
        public string MaHD { get; set; } = string.Empty;


        // ======================================================
        // 6. THÔNG TIN CA BÁN HÀNG
        // ======================================================

        // Mã ca thực hiện nghiệp vụ trả hàng
        [Column("MaCa")]
        [Required]
        [StringLength(50)]
        [Display(Name = "Mã ca bán hàng")]
        public string MaCa { get; set; } = string.Empty;


        // ======================================================
        // 7. THÔNG TIN NHÂN VIÊN
        // ======================================================

        // Mã nhân viên thực hiện trả hàng
        [Column("MaNV")]
        [StringLength(20)]
        [Display(Name = "Mã nhân viên")]
        public string? MaNV { get; set; }


        // ======================================================
        // 8. NAVIGATION PROPERTIES
        // ======================================================

        // Liên kết với bảng HOADON
        [ForeignKey(nameof(MaHD))]
        public HoaDon? HoaDonNavigation { get; set; }

        // Liên kết với bảng CABANHANG
        [ForeignKey(nameof(MaCa))]
        public CaBanHang? CaBanHangNavigation { get; set; }

        // Liên kết với bảng NHANVIEN
        [ForeignKey(nameof(MaNV))]
        public NhanVien? NhanVien { get; set; }

        // Danh sách sản phẩm thuộc phiếu trả hàng
        public ICollection<ChiTietTraHang> ChiTiets { get; set; }
            = new List<ChiTietTraHang>();
    }
}