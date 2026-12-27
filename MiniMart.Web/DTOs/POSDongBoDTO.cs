using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace MiniMart.Web.DTOs
{
    // ==========================================================
    // 1. QUY ƯỚC LOẠI GIAO DỊCH POS
    // ==========================================================

    public static class POSLoaiGiaoDich
    {
        public const string MoCa = "MOCA";
        public const string BanHang = "BANHANG";
        public const string TraHang = "TRAHANG";
        public const string DongCa = "DONGCA";
    }

    // ==========================================================
    // 2. QUY ƯỚC HÌNH THỨC ĐỒNG BỘ DỮ LIỆU
    // ==========================================================

    public static class POSLoaiDongBo
    {
        public const string Full = "FULL";
        public const string Delta = "DELTA";
    }

    // ==========================================================
    // 3. QUY ƯỚC LOẠI THAY ĐỔI DỮ LIỆU
    // ==========================================================

    public static class POSLoaiThayDoi
    {
        public const string Them = "INSERT";
        public const string CapNhat = "UPDATE";
        public const string Xoa = "DELETE";
    }

    // ==========================================================
    // 4. GIAO DỊCH ĐỒNG BỘ TỪ POS LÊN SERVER
    // ==========================================================

    public class POSGiaoDichDTO
    {
        public Guid MaGiaoDich { get; set; }

        [Required, MaxLength(30)]
        [RegularExpression("^(MOCA|BANHANG|TRAHANG|DONGCA)$")]
        public string LoaiGiaoDich { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string MaThamChieu { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string MaNV { get; set; } = string.Empty;

        // Thời điểm có offset +07:00; Server chuẩn hóa trước khi lưu.
        public DateTimeOffset ThoiGianPhatSinh { get; set; }

        public JsonElement DuLieu { get; set; }
    }

    // ==========================================================
    // 5. KẾT QUẢ ĐỒNG BỘ GIAO DỊCH
    // ==========================================================

    public class POSKetQuaDongBoDTO
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;
        public Guid MaGiaoDich { get; set; }
        public bool DaXuLyTruocDo { get; set; }
        public DateTimeOffset? ThoiGianDongBo { get; set; }
        public JsonElement? KetQua { get; set; }
    }

    // ==========================================================
    // 6. THÔNG TIN THIẾT BỊ VÀ PHIÊN BẢN ĐỒNG BỘ
    // ==========================================================

    public class POSThongTinDongBoDTO
    {
        // Thông tin định danh thiết bị POS.
        public Guid UUID { get; set; }
        public string MaST { get; set; } = string.Empty;
        public string MaPOS { get; set; } = string.Empty;

        // Phiên bản cấu trúc IndexedDB.
        public int PhienBanCauTruc { get; set; } = 1;

        // Phiên bản dữ liệu hiện tại trên Server.
        public long PhienBanDuLieu { get; set; }

        // Phiên bản tối thiểu còn được hỗ trợ Delta Sync.
        public long PhienBanToiThieu { get; set; }

        // Thời gian hiện tại của Server.
        public DateTimeOffset ThoiGianMayChu { get; set; }
    }

    // ==========================================================
    // 7. DỮ LIỆU ĐỒNG BỘ HIỆN TẠI
    // ==========================================================

    public class POSDuLieuDongBoDTO
    {
        public POSThongTinDongBoDTO ThongTin { get; set; } = new();

        // Không tuần tự hóa trực tiếp Entity NHANVIEN chứa mật khẩu.
        public Dictionary<string, JsonElement> DuLieu { get; set; } = new();
    }

    // ==========================================================
    // 8. YÊU CẦU KIỂM TRA PHIÊN BẢN DỮ LIỆU
    // ==========================================================

    public class POSKiemTraPhienBanRequest
    {
        // Phiên bản cấu trúc IndexedDB trên POS.
        [Range(1, int.MaxValue)]
        public int PhienBanCauTruc { get; set; } = 1;

        // Phiên bản dữ liệu đã đồng bộ thành công trên POS.
        [Range(typeof(long), "0", "9223372036854775807")]
        public long PhienBanHienTai { get; set; }

        // POS đã hoàn thành Full Sync trước đó hay chưa.
        public bool DaDongBoLanDau { get; set; }
    }

    // ==========================================================
    // 9. KẾT QUẢ KIỂM TRA PHIÊN BẢN DỮ LIỆU
    // ==========================================================

    public class POSKiemTraPhienBanResponse
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;

        public POSThongTinDongBoDTO ThongTin { get; set; } = new();

        // POS có cần cập nhật dữ liệu hay không.
        public bool CanDongBo { get; set; }

        // POS có bắt buộc tải lại toàn bộ dữ liệu hay không.
        public bool CanDongBoToanBo { get; set; }

        // FULL, DELTA hoặc rỗng nếu không cần đồng bộ.
        public string LoaiDongBo { get; set; } = string.Empty;
    }

    // ==========================================================
    // 10. YÊU CẦU FULL SYNC
    // ==========================================================

    public class POSFullSyncRequest
    {
        // Mã phiên đồng bộ do Server cấp.
        public Guid? MaPhienDongBo { get; set; }

        // Tên bảng cần tải dữ liệu.
        [Required, MaxLength(50)]
        public string TenBang { get; set; } = string.Empty;

        // Con trỏ phân trang do Server cấp.
        public string? ConTro { get; set; }

        // Số lượng bản ghi tối đa trong một lần tải.
        [Range(1, 5000)]
        public int KichThuocTrang { get; set; } = 5000;
    }

    // ==========================================================
    // 11. KẾT QUẢ KHỞI TẠO FULL SYNC
    // ==========================================================

    public class POSKhoiTaoFullSyncResponse
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;

        // Mã định danh phiên Full Sync.
        public Guid MaPhienDongBo { get; set; }

        // Thông tin thiết bị và phiên bản dữ liệu.
        public POSThongTinDongBoDTO ThongTin { get; set; } = new();

        // Phiên bản dữ liệu tại thời điểm bắt đầu Full Sync.
        public long PhienBanMucTieu { get; set; }

        // Danh sách bảng POS cần tải xuống.
        public List<string> DanhSachBang { get; set; } = new();

        // Thời gian hết hạn của phiên Full Sync.
        public DateTimeOffset? ThoiGianHetHan { get; set; }
    }

    // ==========================================================
    // 12. KẾT QUẢ FULL SYNC THEO TRANG
    // ==========================================================

    public class POSFullSyncResponse
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;

        public Guid MaPhienDongBo { get; set; }
        public POSThongTinDongBoDTO ThongTin { get; set; } = new();

        // Phiên bản dữ liệu của phiên Full Sync.
        public long PhienBanMucTieu { get; set; }

        // Tên bảng đang đồng bộ.
        public string TenBang { get; set; } = string.Empty;

        // Số lượng bản ghi trả về trong trang hiện tại.
        public int SoLuongBanGhi { get; set; }

        // Bảng hiện tại còn dữ liệu chưa tải hay không.
        public bool ConDuLieu { get; set; }

        // Con trỏ dùng để tải trang tiếp theo.
        public string? ConTroTiepTheo { get; set; }

        // Danh sách bản ghi trong trang hiện tại.
        public List<JsonElement> DuLieu { get; set; } = new();
    }

    // ==========================================================
    // 13. YÊU CẦU DELTA SYNC
    // ==========================================================

    public class POSDeltaSyncRequest
    {
        // Phiên bản cuối cùng đã áp dụng thành công trên POS.
        [Range(typeof(long), "0", "9223372036854775807")]
        public long PhienBanHienTai { get; set; }

        // Phiên bản mục tiêu cố định trong một đợt Delta Sync.
        // Null nếu bắt đầu một đợt đồng bộ mới.
        [Range(typeof(long), "0", "9223372036854775807")]
        public long? PhienBanMucTieu { get; set; }

        // Số lượng thay đổi tối đa trong một lần tải.
        [Range(1, 1000)]
        public int KichThuocTrang { get; set; } = 1000;
    }

    // ==========================================================
    // 14. CHI TIẾT BẢN GHI THAY ĐỔI
    // ==========================================================

    public class POSBanGhiThayDoiDTO
    {
        // Phiên bản của bản ghi thay đổi.
        public long PhienBan { get; set; }

        // Tên bảng có dữ liệu thay đổi.
        public string TenBang { get; set; } = string.Empty;

        // INSERT, UPDATE hoặc DELETE.
        public string LoaiThayDoi { get; set; } = string.Empty;

        // Khóa chính đơn hoặc khóa chính kép của bản ghi.
        public JsonElement KhoaChinh { get; set; }

        // Dữ liệu an toàn đã được Server kiểm tra phạm vi truy cập.
        // Null đối với bản ghi DELETE.
        public JsonElement? DuLieu { get; set; }

        // Thời gian phát sinh thay đổi.
        public DateTimeOffset ThoiGianThayDoi { get; set; }
    }

    // ==========================================================
    // 15. KẾT QUẢ DELTA SYNC
    // ==========================================================

    public class POSDeltaSyncResponse
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;

        public POSThongTinDongBoDTO ThongTin { get; set; } = new();

        // Phiên bản POS gửi lên trước khi đồng bộ.
        public long PhienBanBatDau { get; set; }

        // Phiên bản mục tiêu của đợt Delta Sync.
        public long PhienBanMucTieu { get; set; }

        // Phiên bản cuối cùng Server đã xử lý trong trang hiện tại.
        // POS chỉ lưu sau khi áp dụng thành công toàn bộ trang.
        public long PhienBanTiepTheo { get; set; }

        // Số lượng thay đổi được trả về.
        public int SoLuongThayDoi { get; set; }

        // Còn thay đổi cần xử lý hay không.
        public bool ConDuLieu { get; set; }

        // Yêu cầu Full Sync nếu phiên bản POS không còn được hỗ trợ.
        public bool CanDongBoToanBo { get; set; }

        // Danh sách thay đổi thuộc phạm vi thiết bị POS.
        public List<POSBanGhiThayDoiDTO> DanhSachThayDoi { get; set; } = new();
    }

    // ==========================================================
    // 16. YÊU CẦU HOÀN THÀNH FULL SYNC
    // ==========================================================

    public class POSHoanThanhFullSyncRequest
    {
        public Guid MaPhienDongBo { get; set; }

        [Range(typeof(long), "0", "9223372036854775807")]
        public long PhienBanMucTieu { get; set; }
    }

    // ==========================================================
    // 17. KẾT QUẢ HOÀN THÀNH FULL SYNC
    // ==========================================================

    public class POSHoanThanhFullSyncResponse
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;

        public POSThongTinDongBoDTO ThongTin { get; set; } = new();

        // Phiên bản Full Sync đã hoàn thành.
        public long PhienBanDaDongBo { get; set; }

        // Có thay đổi mới phát sinh trong quá trình Full Sync.
        public bool CanDeltaSync { get; set; }
    }
}