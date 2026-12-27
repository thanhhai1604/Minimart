using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MiniMart.Web.DTOs
{
    // ==========================================================
    // 1. DỮ LIỆU YÊU CẦU ĐĂNG NHẬP POS
    // ==========================================================

    public class POSLoginRequest
    {
        public string TenDN { get; set; } = string.Empty;
        public string MatKhau { get; set; } = string.Empty;
        public string? MaST { get; set; }
        public string? MaPOS { get; set; }
    }

    // ==========================================================
    // 2. KẾT QUẢ ĐĂNG NHẬP POS
    // ==========================================================

    public class POSLoginResponse
    {
        public bool Success { get; set; }
        public bool IsTimeout { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public POSUserDTO? User { get; set; }
        public List<POSTerminalDTO> PosList { get; set; } = new();

        // Thông tin đồng bộ xác thực Offline của thiết bị.
        public POSThongTinXacThucOfflineDTO? XacThucOffline { get; set; }
    }

    // ==========================================================
    // 3. THÔNG TIN NHÂN VIÊN ĐĂNG NHẬP POS
    // ==========================================================

    public class POSUserDTO
    {
        public string MaNV { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string TenDN { get; set; } = string.Empty;
        public string MaST { get; set; } = string.Empty;
        public string TenST { get; set; } = string.Empty;
        public string MaVaiTro { get; set; } = string.Empty;
        public string TenVaiTro { get; set; } = string.Empty;
        public List<string> Permissions { get; set; } = new();
    }

    // ==========================================================
    // 4. THÔNG TIN THIẾT BỊ POS
    // ==========================================================

    public class POSTerminalDTO
    {
        public string MaST { get; set; } = string.Empty;
        public string MaPOS { get; set; } = string.Empty;
        public string TenPOS { get; set; } = string.Empty;
        public int TrangThaiSuDung { get; set; }
    }

    // ==========================================================
    // 5. THÔNG TIN ĐỒNG BỘ XÁC THỰC OFFLINE
    // ==========================================================

    public class POSThongTinXacThucOfflineDTO
    {
        // Định danh thiết bị POS.
        public Guid UUID { get; set; }
        public string MaST { get; set; } = string.Empty;
        public string MaPOS { get; set; } = string.Empty;

        // Phiên bản cấu trúc dữ liệu xác thực Offline.
        public int PhienBanCauTruc { get; set; } = 1;

        // Phiên bản dữ liệu xác thực trên Server.
        public long PhienBanDuLieu { get; set; }

        // Phiên bản tối thiểu hỗ trợ Delta Sync.
        public long PhienBanToiThieu { get; set; }

        // Thiết bị có được phép sử dụng xác thực Offline hay không.
        public bool ChoPhepOffline { get; set; }

        // Thời gian hiện tại của Server.
        public DateTimeOffset ThoiGianMayChu { get; set; }
    }

    // ==========================================================
    // 6. YÊU CẦU ĐỒNG BỘ XÁC THỰC OFFLINE
    // ==========================================================

    public class POSDongBoXacThucOfflineRequest
    {
        // Phiên bản cấu trúc dữ liệu xác thực trên thiết bị.
        [Range(1, int.MaxValue)]
        public int PhienBanCauTruc { get; set; } = 1;

        // Phiên bản xác thực đã đồng bộ thành công.
        [Range(typeof(long), "0", "9223372036854775807")]
        public long PhienBanHienTai { get; set; }

        // Thiết bị đã hoàn thành đồng bộ xác thực lần đầu.
        public bool DaDongBoLanDau { get; set; }

        // Khóa công khai dùng để bảo vệ gói dữ liệu xác thực.
        [Required, MaxLength(8192)]
        public string KhoaCongKhai { get; set; } = string.Empty;
    }

    // ==========================================================
    // 7. THÔNG TIN TÀI KHOẢN XÁC THỰC OFFLINE
    // ==========================================================

    // Chỉ sử dụng bên trong gói dữ liệu xác thực được bảo vệ.
    // Không trả trực tiếp DTO này qua API đăng nhập thông thường.
    public class POSTaiKhoanOfflineDTO
    {
        // Thông tin nhân viên.
        public string MaNV { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string TenDN { get; set; } = string.Empty;

        // Phạm vi siêu thị.
        public string MaST { get; set; } = string.Empty;
        public string TenST { get; set; } = string.Empty;

        // Thông tin vai trò.
        public string MaVaiTro { get; set; } = string.Empty;
        public string TenVaiTro { get; set; } = string.Empty;

        // Trạng thái hoạt động của nhân viên.
        public int TrangThai { get; set; }

        // Danh sách quyền POS của nhân viên.
        public List<string> Permissions { get; set; } = new();

        // Dữ liệu kiểm chứng mật khẩu dành cho xác thực Offline.
        // Tuyệt đối không chứa mật khẩu dạng văn bản thuần.
        public string DuLieuKiemChung { get; set; } = string.Empty;
    }

    // ==========================================================
    // 8. DỮ LIỆU XÁC THỰC OFFLINE
    // ==========================================================

    // Nội dung bên trong gói dữ liệu được mã hóa.
    public class POSDuLieuXacThucOfflineDTO
    {
        // Ràng buộc dữ liệu với thiết bị POS.
        public Guid UUID { get; set; }
        public string MaST { get; set; } = string.Empty;
        public string MaPOS { get; set; } = string.Empty;

        // Phiên bản cấu trúc dữ liệu xác thực.
        public int PhienBanCauTruc { get; set; } = 1;

        // FULL hoặc DELTA.
        public string LoaiDongBo { get; set; } = string.Empty;

        // Phiên bản trước khi đồng bộ.
        public long PhienBanBatDau { get; set; }

        // Phiên bản sau khi đồng bộ.
        public long PhienBanMucTieu { get; set; }

        // Thời gian Server tạo dữ liệu.
        public DateTimeOffset ThoiGianTao { get; set; }

        // Thời hạn sử dụng xác thực Offline nếu có áp dụng.
        public DateTimeOffset? ThoiGianHetHan { get; set; }

        // Danh sách tài khoản cần thêm mới hoặc cập nhật.
        public List<POSTaiKhoanOfflineDTO> DanhSachTaiKhoan { get; set; } = new();

        // Danh sách mã nhân viên cần thu hồi xác thực Offline.
        public List<string> DanhSachThuHoi { get; set; } = new();
    }

    // ==========================================================
    // 9. GÓI DỮ LIỆU XÁC THỰC OFFLINE ĐƯỢC MÃ HÓA
    // ==========================================================

    public class POSGoiXacThucOfflineDTO
    {
        // Phiên bản định dạng gói mã hóa.
        public int PhienBanGoi { get; set; } = 1;

        // Định danh khóa dùng để mã hóa.
        public string MaKhoa { get; set; } = string.Empty;

        // Khóa mã hóa dữ liệu đã được bảo vệ.
        public string KhoaMaHoa { get; set; } = string.Empty;

        // Nonce dùng cho AES-GCM.
        public string Nonce { get; set; } = string.Empty;

        // Nội dung dữ liệu xác thực đã được mã hóa.
        public string DuLieuMaHoa { get; set; } = string.Empty;

        // Authentication Tag kiểm tra tính toàn vẹn dữ liệu.
        public string Tag { get; set; } = string.Empty;

        // Chữ ký Server dùng để xác minh nguồn gốc gói dữ liệu.
        public string ChuKy { get; set; } = string.Empty;
    }

    // ==========================================================
    // 10. KẾT QUẢ ĐỒNG BỘ XÁC THỰC OFFLINE
    // ==========================================================

    public class POSDongBoXacThucOfflineResponse
    {
        public bool ThanhCong { get; set; }
        public string MaLoi { get; set; } = string.Empty;
        public string ThongBao { get; set; } = string.Empty;

        // Thông tin thiết bị và phiên bản xác thực.
        public POSThongTinXacThucOfflineDTO ThongTin { get; set; } = new();

        // Thiết bị có cần cập nhật dữ liệu xác thực hay không.
        public bool CanDongBo { get; set; }

        // Thiết bị có bắt buộc đồng bộ lại toàn bộ hay không.
        public bool CanDongBoToanBo { get; set; }

        // FULL, DELTA hoặc rỗng nếu không cần đồng bộ.
        public string LoaiDongBo { get; set; } = string.Empty;

        // Phiên bản xác thực trước khi đồng bộ.
        public long PhienBanBatDau { get; set; }

        // Phiên bản xác thực sau khi đồng bộ.
        public long PhienBanMucTieu { get; set; }

        // Gói dữ liệu chỉ được giải mã tại ứng dụng MiniMart.POS.
        public POSGoiXacThucOfflineDTO? GoiXacThuc { get; set; }
    }
}