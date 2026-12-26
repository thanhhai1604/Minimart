using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models
{
    [Table("POS_NHATKYDONGBO")]
    public class POSNhatKyDongBo
    {
        // Mã giao dịch do POS tạo, không sinh lại khi gửi lại.
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public Guid MaGiaoDich { get; set; }

        [Required, MaxLength(30)]
        public string LoaiGiaoDich { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string MaThamChieu { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string MaST { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string MaPOS { get; set; } = string.Empty;

        public Guid UUID { get; set; }

        [Required, MaxLength(20)]
        public string MaNV { get; set; } = string.Empty;

        // Thời gian nghiệp vụ GMT+7, DateTimeKind.Unspecified.
        [Column(TypeName = "timestamp without time zone")]
        public DateTime ThoiGianPhatSinh { get; set; }

        [Column(TypeName = "timestamp without time zone")]
        public DateTime ThoiGianDongBo { get; set; }

        [Required, MaxLength(64)]
        public string MaBamDuLieu { get; set; } = string.Empty;

        // Chuỗi JSON do Server tạo, không nhận kết quả từ máy POS.
        [Column(TypeName = "jsonb")]
        public string? KetQua { get; set; }
    }
}
