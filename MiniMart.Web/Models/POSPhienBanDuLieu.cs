using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MiniMart.Web.Models
{
    [Table("POS_PHIENBANDULIEU")]
    public class POSPhienBanDuLieu
    {
        // 1. Khóa chính
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int MaPhienBan { get; set; } = 1;

        // 2. Phiên bản dữ liệu hiện tại trên Server
        public long PhienBan { get; set; } = 0;

        // 3. Phiên bản tối thiểu được hỗ trợ Delta Sync
        public long PhienBanToiThieu { get; set; } = 0;

        // 4. Thời gian cập nhật phiên bản gần nhất (GMT+7)
        [Column(TypeName = "timestamp without time zone")]
        public DateTime ThoiGianCapNhat { get; set; }
    }
}