using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
namespace MiniMart.Web.DTOs
{
    // ======================================================
    // 1. YÊU CẦU MỞ CA BÁN HÀNG
    // ======================================================
    public class POSOpenShiftRequest
    {
        // Tiền mặt đầu ca do nhân viên nhập.
        // Cho phép bằng 0, không cho phép số âm.
        [Required(ErrorMessage = "Vui lòng nhập tiền đầu ca!")]
        [Range(
            typeof(decimal),
            "0",
            "9999999999999999",
            ErrorMessage = "Tiền đầu ca không hợp lệ!"
        )]
        public decimal? TienDauCa { get; set; }
        public string? GhiChu { get; set; }
    }
    // ======================================================
    // 2. THÔNG TIN CA BÁN HÀNG
    // ======================================================
    public class POSShiftInfoDTO
    {
        // Mã ca bán hàng
        public string MaCa { get; set; } = string.Empty;
        // Thời gian mở ca - GMT+7
        public DateTime ThoiGianMo { get; set; }
        // Thời gian đóng ca - GMT+7
        public DateTime? ThoiGianDong { get; set; }
        // Tiền đầu ca còn hiệu lực
        public decimal TienDauCa { get; set; }
        // Tổng tiền bổ sung còn hiệu lực
        public decimal TienBoSung { get; set; }
        // Tổng tiền được cấp còn hiệu lực
        public decimal TongTienCap { get; set; }
        // Tổng số tiền của các giao dịch đã hủy
        public decimal TongTienHuy { get; set; }
        // Số lần bổ sung tiền còn hiệu lực
        public int SoLanBoSung { get; set; }
        // Số lần hủy giao dịch cấp tiền
        public int SoLanHuy { get; set; }
        // Tiền cuối ca
        public decimal TienCuoiCa { get; set; }
        // Tổng tiền bán hàng
        public decimal TongTienBan { get; set; }
        // Trạng thái ca
        // 0: Đã đóng ca
        // 1: Đang mở ca
        public int TrangThai { get; set; }
        // Mã nhân viên mở ca
        public string MaNV { get; set; } = string.Empty;
        // Họ tên nhân viên mở ca
        public string HoTen { get; set; } = string.Empty;
        // Mã siêu thị
        public string MaST { get; set; } = string.Empty;
        // Mã máy POS
        public string MaPOS { get; set; } = string.Empty;
    }
    // ======================================================
    // 3. PHÂN QUYỀN NGHIỆP VỤ POS
    // ======================================================
    public class POSShiftPermissionDTO
    {
        // 3.1. Có quyền bán hàng
        // POS_BANHANG
        public bool CanSell { get; set; }
        public bool CanViewPaymentSettings { get; set; }
        public bool CanSavePaymentSettings { get; set; }
        // 3.2. Có quyền lưu tạm đơn hàng
        // POS_BH_LUUDONHANG
        public bool CanHoldOrder { get; set; }
        // 3.3. Có quyền phục hồi đơn hàng lưu tạm
        // POS_BH_PHUCHOIDONLUUTAM
        public bool CanRestoreHeldOrder { get; set; }
        // 3.4. Có quyền xác nhận bổ sung tiền đầu ca
        // POS_BH_BOSUNGTIENDAUCA
        public bool CanSupplementInitialCash { get; set; }
        // 3.5. Có quyền xác nhận hủy tiền đầu ca
        // POS_BH_HUYTIENDAUCA
        public bool CanCancelInitialCash { get; set; }
        // 3.6. Có quyền trả hàng
        // POS_BH_TRAHANG
        public bool CanReturn { get; set; }
        // 3.7. Có quyền mở ca nếu có quyền bán hàng
        public bool CanOpenShift => CanSell;
        // 3.8. Có quyền xem ca bán hàng
        // POS_BH_CABANHANG
        // Cho phép xem các ca của chính mình trên POS hiện tại.
        public bool CanViewShifts { get; set; }
        // 3.9. Có quyền quản lý ca bán hàng
        // POS_BH_QUANLYCA
        // Yêu cầu đồng thời quyền POS_BH_CABANHANG.
        // Cho phép xem ca của tất cả nhân viên và POS
        // trong siêu thị mà POS hiện tại trực thuộc.
        public bool CanManageShifts { get; set; }
    }
    // ======================================================
    // 4. KẾT QUẢ XỬ LÝ API CA BÁN HÀNG
    // ======================================================
    public class POSShiftResponse
    {
        // Trạng thái xử lý API
        public bool Success { get; set; }
        // Xác định lỗi quá thời gian chờ
        public bool IsTimeout { get; set; }
        // Mã kết quả xử lý
        public string Code { get; set; } = string.Empty;
        // Nội dung thông báo
        public string Message { get; set; } = string.Empty;
        // Trạng thái ca bán hàng hiện tại
        public string ShiftStatus { get; set; } = string.Empty;
        // Màn hình tiếp theo
        public string NextScreen { get; set; } = string.Empty;
        // Thông tin chi tiết ca bán hàng
        public POSShiftInfoDTO? Shift { get; set; }
        // Thông tin phân quyền
        public POSShiftPermissionDTO Permissions { get; set; }
            = new();
    }
    // ======================================================
    // 5. THÔNG TIN XÁC NHẬN NGHIỆP VỤ
    // ======================================================
    public class POSShiftAuthorizationDTO
    {
        // 5.1. Tên đăng nhập của nhân viên xác nhận
        [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập!")]
        public string TenDN { get; set; } = string.Empty;
        // 5.2. Mật khẩu của nhân viên xác nhận
        // Chỉ sử dụng để xác thực nghiệp vụ tại Backend.
        // Không lưu vào Database, Session hoặc IndexedDB.
        // Không trả về trong Response.
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu!")]
        [DataType(DataType.Password)]
        public string MatKhau { get; set; } = string.Empty;
    }
    // ======================================================
    // 6. YÊU CẦU BỔ SUNG TIỀN ĐẦU CA
    // ======================================================
    public class POSSupplementInitialCashRequest
    {
        // 6.1. Mã ca cần bổ sung tiền
        [Required(ErrorMessage = "Thiếu mã ca bán hàng!")]
        [StringLength(
            50,
            ErrorMessage = "Mã ca không được vượt quá 50 ký tự!"
        )]
        public string MaCa { get; set; } = string.Empty;
        // 6.2. Số tiền bổ sung
        // Phải là số nguyên lớn hơn 0.
        // Backend tiếp tục kiểm tra phần thập phân.
        [Required(ErrorMessage = "Vui lòng nhập số tiền bổ sung!")]
        [Range(
            typeof(decimal),
            "1",
            "9999999999999999",
            ErrorMessage = "Số tiền bổ sung phải lớn hơn 0 và hợp lệ!"
        )]
        public decimal? SoTien { get; set; }
        // 6.3. Ghi chú bổ sung tiền
        // Không bắt buộc nhập.
        public string? GhiChu { get; set; }
        // 6.4. Thông tin tài khoản xác nhận bổ sung tiền
        // Yêu cầu quyền POS_BH_BOSUNGTIENDAUCA.
        [Required(ErrorMessage = "Thiếu thông tin xác nhận bổ sung tiền!")]
        public POSShiftAuthorizationDTO? XacNhan { get; set; }
    }
    // ======================================================
    // 7. YÊU CẦU HỦY TIỀN ĐẦU CA
    // ======================================================
    public class POSCancelInitialCashRequest
    {
        // 7.1. Mã ca bán hàng
        [Required(ErrorMessage = "Thiếu mã ca bán hàng!")]
        [StringLength(
            50,
            ErrorMessage = "Mã ca không được vượt quá 50 ký tự!"
        )]
        public string MaCa { get; set; } = string.Empty;
        // 7.2. Mã giao dịch cấp tiền cần hủy
        // Cho phép hủy cả tiền đầu ca và tiền bổ sung.
        [Required(ErrorMessage = "Thiếu mã giao dịch cấp tiền!")]
        [StringLength(
            57,
            ErrorMessage = "Mã giao dịch không được vượt quá 57 ký tự!"
        )]
        public string MaTDC { get; set; } = string.Empty;
        // 7.3. Lý do hủy giao dịch
        // Bắt buộc nhập.
        [Required(ErrorMessage = "Vui lòng nhập lý do hủy tiền!")]
        public string LyDoHuy { get; set; } = string.Empty;
        // 7.4. Thông tin tài khoản xác nhận hủy tiền
        // Yêu cầu quyền POS_BH_HUYTIENDAUCA.
        [Required(ErrorMessage = "Thiếu thông tin xác nhận hủy tiền!")]
        public POSShiftAuthorizationDTO? XacNhan { get; set; }
    }
    // ======================================================
    // 8. THÔNG TIN GIAO DỊCH CẤP TIỀN
    // ======================================================
    public class POSInitialCashDTO
    {
        // 8.1. Mã giao dịch cấp tiền
        public string MaTDC { get; set; } = string.Empty;
        // 8.2. Mã ca bán hàng
        public string MaCa { get; set; } = string.Empty;
        // 8.3. Loại giao dịch
        // 0: Tiền đầu ca.
        // 1: Tiền bổ sung.
        public int Loai { get; set; }
        // 8.4. Tên loại giao dịch
        public string TenLoai => Loai switch
        {
            0 => "Đầu Ca",
            1 => "Bổ Sung",
            _ => "Không Xác Định"
        };
        // 8.5. Số tiền cấp ban đầu
        // Giữ nguyên kể cả khi giao dịch đã bị hủy.
        public decimal SoTien { get; set; }
        // 8.6. Số tiền còn hiệu lực
        public decimal SoTienHieuLuc =>
            TrangThai == 1 ? SoTien : 0m;
        // 8.7. Mã nhân viên cấp tiền
        public string MaNVCapTien { get; set; } = string.Empty;
        // 8.8. Họ tên nhân viên cấp tiền
        public string TenNVCapTien { get; set; } = string.Empty;
        // 8.9. Mã nhân viên nhận tiền
        public string MaNVNhanTien { get; set; } = string.Empty;
        // 8.10. Họ tên nhân viên nhận tiền
        public string TenNVNhanTien { get; set; } = string.Empty;
        // 8.11. Thời gian cấp tiền - GMT+7
        public DateTime ThoiGian { get; set; }
        // 8.12. Ghi chú cấp tiền
        public string? GhiChu { get; set; }
        // 8.13. Trạng thái giao dịch
        // 0: Đã hủy.
        // 1: Còn hiệu lực.
        public int TrangThai { get; set; }
        // 8.14. Tên trạng thái giao dịch
        public string TenTrangThai => TrangThai switch
        {
            0 => "Đã Hủy",
            1 => "Hiệu Lực",
            _ => "Không Xác Định"
        };
        // 8.15. Mã nhân viên xác nhận hủy
        public string? MaNVHuy { get; set; }
        // 8.16. Họ tên nhân viên xác nhận hủy
        public string? TenNVHuy { get; set; }
        // 8.17. Thời gian hủy - GMT+7
        public DateTime? ThoiGianHuy { get; set; }
        // 8.18. Lý do hủy giao dịch
        public string? LyDoHuy { get; set; }
        // 8.19. Giao dịch đủ điều kiện hiển thị thao tác hủy
        // Backend xác định dựa trên trạng thái ca,
        // phạm vi truy cập và trạng thái giao dịch.
        // Không thay thế bước xác thực quyền khi submit.
        public bool CanCancel { get; set; }
    }
    // ======================================================
    // 9. KẾT QUẢ XỬ LÝ API QUẢN LÝ TIỀN ĐẦU CA
    // ======================================================
    public class POSInitialCashResponse : POSShiftResponse
    {
        public bool RequireSupplementAuthorization => true;
        public bool RequireCancelAuthorization => true;
        // 9.1. Giao dịch vừa được bổ sung hoặc hủy
        public POSInitialCashDTO? GiaoDich { get; set; }
        // 9.2. Danh sách toàn bộ lịch sử cấp tiền
        // Bao gồm giao dịch còn hiệu lực và đã hủy.
        public List<POSInitialCashDTO> DanhSachCapTien { get; set; } = [];
        // 9.3. Số dư tiền mặt thực tế của ca
        // Không sử dụng TienCuoiCa thay cho số dư ca đang mở.
        // Null nếu chưa xác định được số dư hợp lệ.
        public decimal? SoDuTienMat { get; set; }
        // 9.4. Tổng số giao dịch cấp tiền
        public int TongSoGiaoDich => DanhSachCapTien.Count;
        // 9.5. Cho phép hiển thị thao tác bổ sung tiền
        // Backend xác định dựa trên trạng thái ca
        // và phạm vi truy cập của nhân viên đăng nhập.
        public bool CanSupplement { get; set; }
    }
    // ======================================================
    // 10. BỘ LỌC DANH SÁCH CA BÁN HÀNG
    // ======================================================
    public class POSShiftFilterDTO
    {
        // 10.1. Lọc theo ngày mở ca - từ ngày
        // Sử dụng ngày theo múi giờ Việt Nam.
        public DateOnly? TuNgay { get; set; }
        // 10.2. Lọc theo ngày mở ca - đến ngày
        // Bao gồm toàn bộ ngày được chọn.
        public DateOnly? DenNgay { get; set; }
        // 10.3. Lọc theo mã nhân viên
        // Null hoặc rỗng: tất cả trong phạm vi được phép.
        [StringLength(
            20,
            ErrorMessage = "Mã nhân viên không hợp lệ!"
        )]
        public string? MaNV { get; set; }
        // 10.4. Lọc theo mã POS
        // Null hoặc rỗng: tất cả trong phạm vi được phép.
        [StringLength(
            20,
            ErrorMessage = "Mã POS không hợp lệ!"
        )]
        public string? MaPOS { get; set; }
        // 10.5. Lọc theo trạng thái ca
        // Null: Tất cả.
        // 0: Đã đóng.
        // 1: Đang mở.
        [Range(
            0,
            1,
            ErrorMessage = "Trạng thái ca không hợp lệ!"
        )]
        public int? TrangThai { get; set; }
        // 10.6. Tìm kiếm theo mã ca bán hàng
        [StringLength(
            50,
            ErrorMessage = "Mã ca không được vượt quá 50 ký tự!"
        )]
        public string? MaCa { get; set; }
        // 10.7. Trang hiện tại
        [Range(
            1,
            int.MaxValue,
            ErrorMessage = "Số trang không hợp lệ!"
        )]
        public int Trang { get; set; } = 1;
        // 10.8. Số dòng dữ liệu trên mỗi trang
        [Range(
            1,
            100,
            ErrorMessage = "Số dòng trên mỗi trang phải từ 1 đến 100!"
        )]
        public int SoDong { get; set; } = 20;
        // Không nhận MaST từ Frontend.
        // Backend luôn xác định MaST từ POS hiện tại.
    }
    // ======================================================
    // 11. THÔNG TIN NHÂN VIÊN PHỤC VỤ BỘ LỌC
    // ======================================================
    public class POSShiftEmployeeDTO
    {
        // 11.1. Mã nhân viên
        public string MaNV { get; set; } = string.Empty;
        // 11.2. Họ tên nhân viên
        public string HoTen { get; set; } = string.Empty;
    }
    // ======================================================
    // 12. THÔNG TIN POS PHỤC VỤ BỘ LỌC
    // ======================================================
    public class POSShiftTerminalDTO
    {
        // 12.1. Mã siêu thị
        public string MaST { get; set; } = string.Empty;
        // 12.2. Mã POS
        public string MaPOS { get; set; } = string.Empty;
        // 12.3. Tên POS
        public string TenPOS { get; set; } = string.Empty;
    }
    // ======================================================
    // 13. THÔNG TIN TÀI CHÍNH CA BÁN HÀNG
    // ======================================================
    public class POSShiftFinancialDTO
    {
        // 13.1. Tiền đầu ca còn hiệu lực
        public decimal TienDauCa { get; set; }
        // 13.2. Tiền bổ sung còn hiệu lực
        public decimal TienBoSung { get; set; }
        // 13.3. Tổng tiền được cấp còn hiệu lực
        public decimal TongTienCap =>
            TienDauCa + TienBoSung;
        // 13.4. Tổng tiền của giao dịch đã hủy
        public decimal TongTienHuy { get; set; }
        // 13.5. Tiền thanh toán bằng tiền mặt
        public decimal TienThanhToanTienMat { get; set; }
        // 13.6. Tiền thanh toán bằng chuyển khoản
        public decimal TienThanhToanChuyenKhoan { get; set; }
        // 13.7. Tiền thanh toán bằng MoMo
        public decimal TienThanhToanMomo { get; set; }
        // 13.8. Tiền COD đã thanh toán
        public decimal TienThanhToanCOD { get; set; }
        // 13.9. Tiền thanh toán bằng phương thức khác
        public decimal TienThanhToanKhac { get; set; }
        // 13.10. Tổng tiền thanh toán Online
        public decimal TienThanhToanOnline =>
            TienThanhToanChuyenKhoan +
            TienThanhToanMomo;
        // 13.11. Tổng tiền thanh toán lưu trên hóa đơn
        public decimal TongTienThanhToan { get; set; }
        // 13.12. Tổng tiền thừa trả khách
        public decimal TongTienThua { get; set; }
        // 13.13. Tổng tiền trả hàng phát sinh trong ca
        public decimal TienTraHang { get; set; }
        // 13.14. Tổng tiền bán hàng thực thu
        // Không bao gồm điểm thưởng và tiền được cấp.
        public decimal TienBanHang =>
            TienThanhToanTienMat +
            TienThanhToanCOD +
            TienThanhToanOnline +
            TienThanhToanKhac -
            TongTienThua;
        // 13.15. Số dư tiền mặt thực tế
        // Không trừ tiền đã hủy thêm lần nữa.
        public decimal TienMat =>
            TongTienCap +
            TienThanhToanTienMat +
            TienThanhToanCOD -
            TongTienThua -
            TienTraHang;
        // 13.16. Tiền cuối ca theo dữ liệu tài chính
        public decimal TienCuoiCa =>
            TongTienCap +
            TienBanHang -
            TienTraHang;
        // 13.17. Tổng số tiền chênh lệch thanh toán
        public decimal ChenhLechThanhToan { get; set; }
        // 13.18. Số đơn hàng có chênh lệch thanh toán
        public int SoDonChenhLech { get; set; }
        // 13.19. Kiểm tra số dư tiền mặt
        public bool TienMatHopLe => TienMat >= 0m;
        // 13.20. Kiểm tra tiền cuối ca
        public bool TienCuoiCaHopLe => TienCuoiCa >= 0m;
        // 13.21. Lỗi dữ liệu tiền đầu ca
        public string? LoiTienDauCa { get; set; }
        // 13.22. Kiểm tra tính hợp lệ của dữ liệu tài chính
        public bool DuLieuTaiChinhHopLe =>
            LoiTienDauCa == null &&
            TienMatHopLe &&
            TienCuoiCaHopLe;
    }
    // ======================================================
    // 14. THÔNG TIN MỘT DÒNG TRONG DANH SÁCH CA
    // ======================================================
    public class POSShiftListItemDTO : POSShiftInfoDTO
    {
        // 14.1. Tên siêu thị
        public string TenST { get; set; } = string.Empty;
        // 14.2. Tên POS
        public string TenPOS { get; set; } = string.Empty;
        // 14.3. Tên trạng thái ca
        public string TenTrangThai => TrangThai switch
        {
            0 => "Đã Đóng",
            1 => "Đang Mở",
            _ => "Không Xác Định"
        };
        // 14.4. Tổng tiền trả hàng phát sinh trong ca
        public decimal TongTienTra { get; set; }
        // 14.5. Số dư tiền mặt thực tế
        public decimal SoDuTienMat { get; set; }
        // 14.6. Tiền cuối ca theo dữ liệu tài chính hiện tại
        // Phân biệt với TienCuoiCa lưu trong Database.
        public decimal TienCuoiCaThucTe { get; set; }
        // 14.7. Tiền bán hàng thực thu
        public decimal TienBanHangThucTe { get; set; }
        // 14.8. Tổng số đơn hàng thuộc ca
        public int TongSoDonHang { get; set; }
        // 14.9. Tổng số đơn hàng đã thanh toán
        public int SoDonDaThanhToan { get; set; }
        // 14.10. Tổng số phiếu trả hàng phát sinh trong ca
        public int TongSoPhieuTraHang { get; set; }
        // 14.11. Xác định ca thuộc nhân viên đang đăng nhập
        public bool LaCaCuaToi { get; set; }
        // 14.12. Xác định ca thuộc POS hiện tại
        public bool LaCaCuaPOSHienTai { get; set; }
        // 14.13. Xác định dữ liệu tài chính hợp lệ
        public bool DuLieuTaiChinhHopLe { get; set; }
    }
    // ======================================================
    // 15. KẾT QUẢ API DANH SÁCH CA BÁN HÀNG
    // ======================================================
    public class POSShiftListResponse : POSShiftResponse
    {
        // 15.1. Mã siêu thị của POS hiện tại
        public string MaST { get; set; } = string.Empty;
        // 15.2. Tên siêu thị của POS hiện tại
        public string TenST { get; set; } = string.Empty;
        // 15.3. Mã POS hiện tại
        public string MaPOS { get; set; } = string.Empty;
        // 15.4. Tên POS hiện tại
        public string TenPOS { get; set; } = string.Empty;
        // 15.5. Mã nhân viên đang đăng nhập
        public string MaNV { get; set; } = string.Empty;
        // 15.6. Họ tên nhân viên đang đăng nhập
        public string HoTen { get; set; } = string.Empty;
        // 15.7. Giới hạn dữ liệu theo nhân viên đăng nhập
        public bool GioiHanNhanVien { get; set; }
        // 15.8. Giới hạn dữ liệu theo POS hiện tại
        public bool GioiHanPOS { get; set; }
        // 15.9. Danh sách nhân viên phục vụ bộ lọc
        public List<POSShiftEmployeeDTO> DanhSachNhanVien
        {
            get; set;
        } = [];
        // 15.10. Danh sách POS phục vụ bộ lọc
        public List<POSShiftTerminalDTO> DanhSachPOS
        {
            get; set;
        } = [];
        // 15.11. Danh sách ca bán hàng
        public List<POSShiftListItemDTO> DanhSachCaBanHang
        {
            get; set;
        } = [];
        // 15.12. Bộ lọc đã được Backend áp dụng
        public POSShiftFilterDTO BoLoc { get; set; } = new();
        // 15.13. Trang hiện tại
        public int Trang { get; set; } = 1;
        // 15.14. Số dòng trên mỗi trang
        public int SoDong { get; set; } = 20;
        // 15.15. Tổng số ca thỏa mãn bộ lọc
        public int TongSoCa { get; set; }
        // 15.16. Tổng số trang
        public int TongSoTrang =>
            SoDong > 0
                ? (int)Math.Ceiling((decimal)TongSoCa / SoDong)
                : 0;
        // 15.17. Số ca trả về trong trang hiện tại
        public int SoCaTrongTrang => DanhSachCaBanHang.Count;
    }
    // ======================================================
    // 16. KẾT QUẢ API CHI TIẾT CA BÁN HÀNG
    // ======================================================
    public class POSShiftDetailsResponse : POSInitialCashResponse
    {
        // 16.1. Thông tin chi tiết ca bán hàng
        public POSShiftListItemDTO? ChiTietCa { get; set; }
        // 16.2. Thông tin tài chính của ca
        public POSShiftFinancialDTO? TaiChinh { get; set; }
        // 16.3. Cảnh báo dữ liệu tài chính
        public string? CanhBaoSoDu { get; set; }
    }
}