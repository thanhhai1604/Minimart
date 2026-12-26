using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models;

[Table("POS_NHATKYTHAYDOIDULIEU")]
public class POSNhatKyThayDoiDuLieu
{
    // 1. Phiên bản thay đổi dữ liệu
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public long PhienBan { get; set; }

    // 2. Tên bảng phát sinh thay đổi
    [Required]
    [MaxLength(50)]
    public string TenBang { get; set; } = string.Empty;

    // 3. Loại thay đổi: INSERT, UPDATE, DELETE
    [Required]
    [MaxLength(10)]
    public string LoaiThayDoi { get; set; } = string.Empty;

    // 4. Khóa chính của bản ghi thay đổi
    [Required]
    [Column(TypeName = "jsonb")]
    public string KhoaChinh { get; set; } = "{}";

    // 5. Mã siêu thị sau khi thay đổi
    public string? MaST { get; set; }

    // 6. Mã siêu thị trước khi thay đổi
    public string? MaSTCu { get; set; }

    // 7. Nội dung bản ghi sau khi thay đổi
    // INSERT, UPDATE: Có dữ liệu
    // DELETE: NULL
    [Column(TypeName = "jsonb")]
    public string? DuLieu { get; set; }

    // 8. Nội dung bản ghi trước khi thay đổi
    // UPDATE, DELETE: Có dữ liệu
    // INSERT: NULL
    [Column(TypeName = "jsonb")]
    public string? DuLieuCu { get; set; }

    // 9. Thời gian thay đổi dữ liệu GMT+7
    [Column(TypeName = "timestamp without time zone")]
    public DateTime ThoiGianThayDoi { get; set; }
}