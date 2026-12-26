using System.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.DTOs;
using MiniMart.Web.Models;
using Npgsql;
namespace MiniMart.Web.Controllers.Api;

[ApiController]
[Route("api/pos/shift")]
public partial class POSShiftController(MiniMartDbContext db) : ControllerBase
{
    // ======================================================
    // 1. LẤY THỜI GIAN VIỆT NAM
    // ======================================================
    private static DateTime GetVietnamTime() =>
        DateTime.SpecifyKind(
            DateTime.UtcNow.AddHours(7),
            DateTimeKind.Unspecified);
    // ======================================================
    // 2. TRẢ VỀ THÔNG BÁO LỖI
    // ======================================================
    private ObjectResult Error(
        int status,
        string code,
        string message) =>
        StatusCode(status, new POSShiftResponse
        {
            Code = code,
            Message = message
        });
    // ======================================================
    // 3. XÁC THỰC NHÂN VIÊN, THIẾT BỊ VÀ PHÂN QUYỀN
    // ======================================================
    private async Task<(
        string NV,
        string ST,
        string POS,
        POSShiftPermissionDTO Rights)?> GetContext()
    {
        // 3.1. Lấy thông tin phiên đăng nhập
        var session = HttpContext.Session;
        var nv = session.GetString("POS.MaNV");
        var st = session.GetString("POS.MaST");
        var pos = session.GetString("POS.MaPOS");
        // 3.2. Kiểm tra thông tin phiên đăng nhập
        if (string.IsNullOrEmpty(nv) ||
            string.IsNullOrEmpty(st) ||
            string.IsNullOrEmpty(pos) ||
            !Guid.TryParse(
                session.GetString("POS.UUID"),
                out var uuid) ||
            uuid == Guid.Empty)
        {
            return null;
        }
        // 3.3. Kiểm tra thiết bị POS
        var posHopLe = await db.POS
            .AsNoTracking()
            .AnyAsync(p =>
                p.MaST == st &&
                p.MaPOS == pos &&
                p.UUID == uuid &&
                p.TrangThai == 1);
        // 3.4. Kiểm tra siêu thị
        var sieuThiHopLe = await db.SieuThis
            .AsNoTracking()
            .AnyAsync(s =>
                s.MaST == st &&
                s.TrangThai == 1);
        if (!posHopLe || !sieuThiHopLe)
        {
            return null;
        }
        // 3.5. Kiểm tra nhân viên
        var employee = await db.NhanViens
            .AsNoTracking()
            .FirstOrDefaultAsync(n =>
                n.MaNV == nv &&
                n.TrangThai == 1);
        if (employee == null ||
            (employee.MaST != null &&
             employee.MaST != st))
        {
            return null;
        }
        // 3.6. Lấy danh sách quyền
        var permissions = await GetPermissions(
            employee.MaVaiTro ?? string.Empty);
        // 3.7. Kiểm tra quyền truy cập POS
        if (!permissions.Contains("POS"))
        {
            return null;
        }
        // 3.8. Kiểm tra quyền bán hàng
        bool parent = permissions.Contains("POS_BANHANG");
        // 3.9. Xác định các quyền nghiệp vụ bán hàng
        return (
            nv,
            st,
            pos,
            new POSShiftPermissionDTO
            {
                CanSell = parent,
                CanViewPaymentSettings = permissions.Contains("POS_CAUHINH"),
                CanSavePaymentSettings = permissions.Contains("POS_CAUHINH") &&
                    permissions.Contains("POS_CH_LUU_PTTT"),
                CanViewShifts = parent && permissions.Contains("POS_BH_CABANHANG"),
                CanManageShifts = parent && permissions.Contains("POS_BH_CABANHANG") &&
                    permissions.Contains("POS_BH_QUANLYCA"),
                CanHoldOrder = parent &&
                    permissions.Contains("POS_BH_LUUDONHANG"),
                CanRestoreHeldOrder = parent &&
                    permissions.Contains("POS_BH_PHUCHOIDONLUUTAM"),
                CanSupplementInitialCash = parent &&
                    permissions.Contains("POS_BH_BOSUNGTIENDAUCA"),
                CanCancelInitialCash = parent &&
                    permissions.Contains("POS_BH_HUYTIENDAUCA"),
                CanReturn = parent &&
                    permissions.Contains("POS_BH_TRAHANG")
            });
    }
    // ======================================================
    // 4. TÌM CA ĐANG MỞ CỦA POS HIỆN TẠI
    // ======================================================
    private Task<CaBanHang?> FindShift(
        string st,
        string pos)
    {
        return db.CaBanHangs
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.MaST == st &&
                c.MaPOS == pos &&
                c.TrangThai == 1);
    }
    // ======================================================
    // 5. XÁC ĐỊNH THÔNG TIN CA VÀ MÀN HÌNH TIẾP THEO
    // ======================================================
    private async Task<POSShiftResponse> Describe(
        string nv,
        POSShiftPermissionDTO rights,
        CaBanHang? shift)
    {
        // 5.1. Khởi tạo kết quả
        var result = new POSShiftResponse
        {
            Success = true,
            Code = "OK",
            Permissions = rights
        };
        // 5.2. Kiểm tra quyền mở ca
        if (!rights.CanOpenShift)
        {
            result.ShiftStatus = "NO_PERMISSION";
            result.NextScreen = "NoPermission";
            result.Message =
                "Tài khoản đăng nhập không có quyền bán hàng!";
            return result;
        }
        // 5.3. POS chưa có ca đang mở
        if (shift == null)
        {
            result.ShiftStatus = "NO_SHIFT";
            result.NextScreen = "OpenShift";
            return result;
        }
        // 5.4. Lấy toàn bộ lịch sử cấp tiền
        var danhSachCapTien = await db.TienDauCas
            .AsNoTracking()
            .Where(x => x.MaCa == shift.MaCa)
            .OrderBy(x => x.Loai)
            .ThenBy(x => x.ThoiGian)
            .ThenBy(x => x.MaTDC)
            .ToListAsync();
        // 5.5. Kiểm tra mỗi ca có đúng một bản ghi đầu ca
        var danhSachTienDauCa = danhSachCapTien
            .Where(x => x.Loai == 0)
            .ToList();
        if (danhSachTienDauCa.Count != 1)
        {
            result.Success = false;
            result.Code = "INVALID_SHIFT_INITIAL_CASH";
            result.ShiftStatus = "INVALID_SHIFT";
            result.Message =
                "Dữ liệu tiền đầu ca không hợp lệ!";
            return result;
        }
        var tienDauCa = danhSachTienDauCa[0];
        // 5.6. Kiểm tra bản ghi tiền đầu ca
        if (tienDauCa.MaTDC != shift.MaCa + "-DC-001" ||
            tienDauCa.SoTien < 0 ||
            tienDauCa.MaNVCapTien != shift.MaNV ||
            tienDauCa.MaNVNhanTien != shift.MaNV)
        {
            result.Success = false;
            result.Code = "INVALID_SHIFT_INITIAL_CASH";
            result.ShiftStatus = "INVALID_SHIFT";
            result.Message =
                "Thông tin tiền đầu ca không hợp lệ!";
            return result;
        }
        // 5.7. Kiểm tra toàn bộ giao dịch cấp tiền
        foreach (var giaoDich in danhSachCapTien)
        {
            var loi = ValidateCashRecord(shift, giaoDich);
            if (loi != null)
            {
                result.Success = false;
                result.Code = "INVALID_SHIFT_CASH_RECORD";
                result.ShiftStatus = "INVALID_SHIFT";
                result.Message = loi;
                return result;
            }
        }
        // 5.8. Tính tiền đầu ca còn hiệu lực
        decimal soTienDauCa = tienDauCa.TrangThai == 1
            ? tienDauCa.SoTien
            : 0m;
        // 5.9. Tính tổng tiền bổ sung còn hiệu lực
        decimal tienBoSung = danhSachCapTien
            .Where(x => x.Loai == 1 &&
                        x.TrangThai == 1)
            .Sum(x => x.SoTien);
        // 5.10. Tính tổng tiền được cấp còn hiệu lực
        decimal tongTienCap = soTienDauCa + tienBoSung;
        // 5.11. Tính tổng số tiền đã hủy
        decimal tongTienHuy = danhSachCapTien
            .Where(x => x.TrangThai == 0)
            .Sum(x => x.SoTien);
        // 5.12. Đếm số lần bổ sung còn hiệu lực
        int soLanBoSung = danhSachCapTien
            .Count(x => x.Loai == 1 &&
                        x.TrangThai == 1);
        // 5.13. Đếm số lần hủy giao dịch
        int soLanHuy = danhSachCapTien
            .Count(x => x.TrangThai == 0);
        // 5.14. Lấy thông tin nhân viên
        var hoTen = await db.NhanViens
            .AsNoTracking()
            .Where(n => n.MaNV == shift.MaNV)
            .Select(n => n.HoTen)
            .FirstOrDefaultAsync() ?? string.Empty;
        // 5.15. Trả thông tin ca bán hàng
        result.Shift = new POSShiftInfoDTO
        {
            MaCa = shift.MaCa,
            MaNV = shift.MaNV,
            MaST = shift.MaST,
            MaPOS = shift.MaPOS,
            ThoiGianMo = shift.ThoiGianMo,
            ThoiGianDong = shift.ThoiGianDong,
            TienDauCa = soTienDauCa,
            TienBoSung = tienBoSung,
            TongTienCap = tongTienCap,
            TongTienHuy = tongTienHuy,
            SoLanBoSung = soLanBoSung,
            SoLanHuy = soLanHuy,
            TienCuoiCa = shift.TienCuoiCa,
            TongTienBan = shift.TongTienBan,
            TrangThai = shift.TrangThai,
            HoTen = hoTen
        };
        // 5.16. Ca bán hàng đã đóng
        if (shift.TrangThai == 0)
        {
            result.ShiftStatus = "CLOSED_SHIFT";
            result.NextScreen = "ShiftDetails";
            return result;
        }
        // 5.17. POS đang có ca của nhân viên khác
        if (shift.MaNV != nv)
        {
            result.ShiftStatus = "SHIFT_CONFLICT";
            result.NextScreen = "ShiftConflict";
            result.Message =
                "Máy POS đang có ca chưa đóng của nhân viên khác!";
        }
        // 5.18. POS đang có ca của nhân viên hiện tại
        else
        {
            result.ShiftStatus = "ACTIVE_SHIFT";
            result.NextScreen = "Sales";
        }
        return result;
    }
    // ======================================================
    // 6. API KIỂM TRA CA HIỆN TẠI
    // ======================================================
    [HttpGet("current")]
    public async Task<IActionResult> Current()
    {
        // 6.1. Kiểm tra phiên đăng nhập
        var context = await GetContext();
        if (context == null)
        {
            return Error(
                401,
                "INVALID_SESSION",
                "Phiên đăng nhập POS không hợp lệ!");
        }
        var (nv, st, pos, rights) = context.Value;
        // 6.2. Lấy ca đang mở
        var shift = rights.CanOpenShift
            ? await FindShift(st, pos)
            : null;
        // 6.3. Trả thông tin ca
        var result = await Describe(nv, rights, shift);
        if (!result.Success)
        {
            return Conflict(result);
        }
        return Ok(result);
    }
    // ======================================================
    // 7. API MỞ CA BÁN HÀNG
    // ======================================================
    [HttpPost("open")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(
        [FromBody] POSOpenShiftRequest request)
    {
        // 7.1. Kiểm tra phiên đăng nhập
        var context = await GetContext();
        if (context == null)
        {
            return Error(
                401,
                "INVALID_SESSION",
                "Phiên đăng nhập POS không hợp lệ!");
        }
        var (nv, st, pos, rights) = context.Value;
        // 7.2. Kiểm tra quyền mở ca
        if (!rights.CanOpenShift)
        {
            return Error(
                403,
                "NO_PERMISSION",
                "Bạn không có quyền mở ca!");
        }
        // 7.3. Kiểm tra số tiền đầu ca
        if (request.TienDauCa is not decimal money ||
            money < 0 ||
            money > 9999999999999999m ||
            money != decimal.Truncate(money))
        {
            return Error(
                400,
                "INVALID_AMOUNT",
                "Tiền đầu ca phải là số nguyên không âm hợp lệ!");
        }
        // 7.4. Khởi tạo transaction
        await using var giaoDich =
            await db.Database.BeginTransactionAsync();
        try
        {
            // 7.5. Kiểm tra POS đã có ca đang mở chưa
            if (await FindShift(st, pos) != null)
            {
                await giaoDich.RollbackAsync();
                return Error(
                    409,
                    "SHIFT_ALREADY_OPEN",
                    "Máy POS đã có ca đang mở!");
            }
            // 7.6. Lấy thời gian mở ca
            var now = GetVietnamTime();
            // 7.7. Sinh mã ca bán hàng
            var code = FormattableString.Invariant(
                $"CA-{st}-{pos}-{now:ddMMyyyyHHmmss}");
            if (code.Length > 50)
            {
                await giaoDich.RollbackAsync();
                return Error(
                    400,
                    "SHIFT_CODE_TOO_LONG",
                    "Mã ca vượt quá 50 ký tự!");
            }
            // 7.8. Sinh mã tiền đầu ca
            var maTDC = code + "-DC-001";
            // 7.9. Khởi tạo bản ghi CABANHANG
            var shift = new CaBanHang
            {
                MaCa = code,
                MaNV = nv,
                MaST = st,
                MaPOS = pos,
                ThoiGianMo = now,
                ThoiGianDong = null,
                TienCuoiCa = 0m,
                TongTienBan = 0m,
                TrangThai = 1
            };
            // 7.10. Khởi tạo bản ghi TIENDAUCA
            var tienDauCa = new TienDauCa
            {
                MaTDC = maTDC,
                MaCa = code,
                Loai = 0,
                SoTien = money,
                MaNVCapTien = nv,
                MaNVNhanTien = nv,
                ThoiGian = now,
                GhiChu = string.IsNullOrWhiteSpace(request.GhiChu) ? null : request.GhiChu.Trim(),
                TrangThai = 1,
                MaNVHuy = null,
                ThoiGianHuy = null,
                LyDoHuy = null
            };
            // 7.11. Thêm dữ liệu vào DbContext
            db.CaBanHangs.Add(shift);
            db.TienDauCas.Add(tienDauCa);
            // 7.12. Lưu đồng thời hai bản ghi
            await db.SaveChangesAsync();
            // 7.13. Kiểm tra kết quả trước khi commit
            var result = await Describe(nv, rights, shift);
            if (!result.Success)
            {
                await giaoDich.RollbackAsync();
                return Conflict(result);
            }
            // 7.14. Hoàn thành transaction
            await giaoDich.CommitAsync();
            result.Message = "Mở ca thành công!";
            return Ok(result);
        }
        // 7.15. Xử lý trùng mã ca
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await giaoDich.RollbackAsync();
            return Error(
                409,
                "SHIFT_DUPLICATE",
                "Ca đã tồn tại hoặc mã ca bị trùng. " +
                "Vui lòng kiểm tra ca hiện tại và thử lại!");
        }
        // 7.16. Xử lý lỗi cập nhật Database
        catch (DbUpdateException)
        {
            await giaoDich.RollbackAsync();
            return Error(
                500,
                "SHIFT_SAVE_FAILED",
                "Không thể lưu thông tin ca bán hàng " +
                "và tiền đầu ca!");
        }
    }
    // ======================================================
    // 8. KIỂM TRA TÍNH HỢP LỆ CỦA GIAO DỊCH CẤP TIỀN
    // ======================================================
    private static string? ValidateCashRecord(
        CaBanHang shift,
        TienDauCa giaoDich)
    {
        // 8.1. Kiểm tra mã ca bán hàng
        if (giaoDich.MaCa != shift.MaCa)
        {
            return "Giao dịch cấp tiền không thuộc ca bán hàng!";
        }
        // 8.2. Kiểm tra loại giao dịch
        if (giaoDich.Loai != 0 &&
            giaoDich.Loai != 1)
        {
            return "Loại giao dịch cấp tiền không hợp lệ!";
        }
        // 8.3. Kiểm tra nhân viên cấp tiền
        if (string.IsNullOrWhiteSpace(giaoDich.MaNVCapTien))
        {
            return "Giao dịch thiếu thông tin nhân viên cấp tiền!";
        }
        // 8.4. Kiểm tra nhân viên nhận tiền
        if (giaoDich.MaNVNhanTien != shift.MaNV)
        {
            return "Nhân viên nhận tiền không khớp với nhân viên mở ca!";
        }
        // 8.5. Kiểm tra số tiền giao dịch
        if (giaoDich.Loai == 0 &&
            giaoDich.SoTien < 0m)
        {
            return "Tiền đầu ca không được nhỏ hơn 0!";
        }
        if (giaoDich.Loai == 1 &&
            giaoDich.SoTien <= 0m)
        {
            return "Tiền bổ sung phải lớn hơn 0!";
        }
        // 8.6. Kiểm tra trạng thái giao dịch
        if (giaoDich.TrangThai != 0 &&
            giaoDich.TrangThai != 1)
        {
            return "Trạng thái giao dịch cấp tiền không hợp lệ!";
        }
        // 8.7. Kiểm tra giao dịch còn hiệu lực
        if (giaoDich.TrangThai == 1)
        {
            if (giaoDich.MaNVHuy != null ||
                giaoDich.ThoiGianHuy != null ||
                giaoDich.LyDoHuy != null)
            {
                return "Giao dịch còn hiệu lực không được chứa thông tin hủy!";
            }
        }
        // 8.8. Kiểm tra giao dịch đã hủy
        if (giaoDich.TrangThai == 0)
        {
            // 8.8.1. Kiểm tra nhân viên xác nhận hủy
            if (string.IsNullOrWhiteSpace(giaoDich.MaNVHuy))
            {
                return "Giao dịch đã hủy thiếu thông tin nhân viên hủy!";
            }
            // 8.8.2. Kiểm tra thời gian hủy
            if (!giaoDich.ThoiGianHuy.HasValue ||
                giaoDich.ThoiGianHuy.Value < giaoDich.ThoiGian)
            {
                return "Thời gian hủy giao dịch không hợp lệ!";
            }
            // 8.8.3. Kiểm tra lý do hủy
            if (string.IsNullOrWhiteSpace(giaoDich.LyDoHuy))
            {
                return "Giao dịch đã hủy thiếu lý do hủy!";
            }
        }
        // 8.9. Giao dịch cấp tiền hợp lệ
        return null;
    }
    // ======================================================
    // 9. LẤY DANH SÁCH QUYỀN THEO VAI TRÒ
    // ======================================================
    private async Task<List<string>> GetPermissions(
        string maVaiTro)
    {
        return await db.Database
            .SqlQueryRaw<string>(
                @"SELECT ""MaPQ"" AS ""Value""
                  FROM ""VAITRO_PHANQUYEN""
                  WHERE ""MaVaiTro"" = {0}",
                maVaiTro)
            .ToListAsync();
    }
    // ======================================================
    // 10. XÁC THỰC NHÂN VIÊN XÁC NHẬN NGHIỆP VỤ
    // ======================================================
    private async Task<(
        NhanVien? Employee,
        string Code,
        string Message)> AuthorizeEmployee(
        POSShiftAuthorizationDTO? request,
        string maST,
        string requiredPermission)
    {
        // 10.1. Kiểm tra thông tin xác nhận
        if (request == null ||
            string.IsNullOrWhiteSpace(request.TenDN) ||
            string.IsNullOrWhiteSpace(request.MatKhau))
        {
            return (
                null,
                "INVALID_AUTHORIZATION",
                "Vui lòng nhập tên đăng nhập và mật khẩu!");
        }
        // 10.2. Tìm tài khoản nhân viên đang hoạt động
        var tenDN = request.TenDN.Trim();
        var employee = await db.NhanViens
            .AsNoTracking()
            .FirstOrDefaultAsync(n =>
                n.TenDN == tenDN &&
                n.TrangThai == 1);
        if (employee == null ||
            string.IsNullOrWhiteSpace(employee.MatKhau))
        {
            return (
                null,
                "INVALID_CREDENTIALS",
                "Tên đăng nhập hoặc mật khẩu không chính xác!");
        }
        // 10.3. Xác thực mật khẩu
        var passwordHasher = new PasswordHasher<NhanVien>();
        PasswordVerificationResult verifyResult;
        try
        {
            verifyResult = passwordHasher.VerifyHashedPassword(
                employee,
                employee.MatKhau,
                request.MatKhau);
        }
        catch (FormatException)
        {
            verifyResult = PasswordVerificationResult.Failed;
        }
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            return (
                null,
                "INVALID_CREDENTIALS",
                "Tên đăng nhập hoặc mật khẩu không chính xác!");
        }
        // 10.4. Kiểm tra phạm vi siêu thị
        if (employee.MaST != null &&
            employee.MaST != maST)
        {
            return (
                null,
                "INVALID_STORE_SCOPE",
                "Nhân viên xác nhận không thuộc phạm vi siêu thị!");
        }
        // 10.5. Lấy danh sách quyền
        var permissions = await GetPermissions(
            employee.MaVaiTro ?? string.Empty);
        // 10.6. Kiểm tra quyền nghiệp vụ
        if (!permissions.Contains("POS") ||
            !permissions.Contains("POS_BANHANG") ||
            !permissions.Contains(requiredPermission))
        {
            return (
                null,
                "AUTHORIZATION_NO_PERMISSION",
                "Tài khoản xác nhận không có quyền thực hiện nghiệp vụ!");
        }
        // 10.7. Không thay đổi phiên đăng nhập POS
        return (
            employee,
            "OK",
            string.Empty);
    }
    // ======================================================
    // 11. TÌM CA BÁN HÀNG THEO PHẠM VI TRUY CẬP
    // ======================================================
    private async Task<CaBanHang?> LockShift(
        string maCa, string maNV, string maST, string maPOS, bool manager)
    {
        var rows = await db.CaBanHangs.FromSqlInterpolated(
            $@"SELECT * FROM ""CABANHANG""
               WHERE ""MaCa"" = {maCa} AND ""MaST"" = {maST}
               AND ({manager} OR (""MaNV"" = {maNV} AND ""MaPOS"" = {maPOS}))
               FOR UPDATE").ToListAsync();
        return rows.SingleOrDefault();
    }

    private async Task<decimal> CalculateCashBalance(
        string maCa,
        decimal tongTienCap)
    {
        // 13.1. Lấy hóa đơn đã thanh toán
        // 1: Hoàn thành.
        // 2: Đã trả một phần.
        // 3: Đã trả toàn bộ.
        var hoaDonDaThanhToan = db.HoaDons
            .AsNoTracking()
            .Where(hd =>
                hd.MaCa == maCa &&
                (hd.TrangThai == 1 ||
                 hd.TrangThai == 2 ||
                 hd.TrangThai == 3));
        // 13.2. Lấy mã hóa đơn
        var dsMaHD = hoaDonDaThanhToan
            .Select(hd => hd.MaHD);
        // 13.3. Lấy chi tiết thanh toán
        var dsThanhToan = await db.ChiTietThanhToans
            .AsNoTracking()
            .Where(ct => dsMaHD.Contains(ct.MaHD))
            .Select(ct => new
            {
                ct.MaPTTT,
                ct.SoTienThanhToan
            })
            .ToListAsync();
        // 13.4. Tính tiền thanh toán bằng tiền mặt
        decimal tienThanhToanTienMat = dsThanhToan
            .Where(ct => string.Equals(
                ct.MaPTTT?.Trim(),
                "TIENMAT",
                StringComparison.OrdinalIgnoreCase))
            .Sum(ct => ct.SoTienThanhToan);
        // 13.5. Tính tiền COD đã thanh toán
        decimal tienThanhToanCOD = dsThanhToan
            .Where(ct => string.Equals(
                ct.MaPTTT?.Trim(),
                "COD",
                StringComparison.OrdinalIgnoreCase))
            .Sum(ct => ct.SoTienThanhToan);
        // 13.6. Tính tổng tiền thừa
        decimal tongTienThua = await hoaDonDaThanhToan
            .SumAsync(hd => hd.TienThua ?? 0m);
        // 13.7. Tính tổng tiền trả hàng trong ca
        // Bao gồm trả hàng của hóa đơn thuộc ca trước.
        decimal tienTraHang = await db.TraHangs
            .AsNoTracking()
            .Where(th => th.MaCa == maCa)
            .SumAsync(th => th.TongTienTra ?? 0m);
        // 13.8. Tính số dư tiền mặt
        // Công thức thống nhất với Back Office.
        // Không trừ tiền đã hủy thêm lần nữa.
        return tongTienCap
            + tienThanhToanTienMat
            + tienThanhToanCOD
            - tongTienThua
            - tienTraHang;
    }
    // ======================================================
    // 14. TẠO RESPONSE QUẢN LÝ TIỀN ĐẦU CA
    // ======================================================
    private async Task<POSInitialCashResponse> DescribeInitialCash(
        string maNV,
        POSShiftPermissionDTO rights,
        CaBanHang shift,
        string? maGiaoDich = null)
    {
        // 14.1. Lấy thông tin tổng hợp ca bán hàng
        var shiftResult = await Describe(
            shift.MaNV,
            rights,
            shift);
        // 14.2. Khởi tạo response
        var result = new POSInitialCashResponse
        {
            Success = shiftResult.Success,
            IsTimeout = shiftResult.IsTimeout,
            Code = shiftResult.Code,
            Message = shiftResult.Message,
            ShiftStatus = shiftResult.ShiftStatus,
            NextScreen = shiftResult.NextScreen,
            Shift = shiftResult.Shift,
            Permissions = shiftResult.Permissions
        };
        // 14.3. Kiểm tra dữ liệu ca
        if (!result.Success || result.Shift == null)
        {
            result.Success = false;
            return result;
        }
        // 14.4. Xác định điều kiện hiển thị thao tác
        bool canOperate =
            rights.CanSell &&
            shift.TrangThai == 1 &&
            shift.ThoiGianDong == null && rights.CanViewShifts &&
            (shift.MaNV == maNV || rights.CanManageShifts);
        // 14.5. Lấy toàn bộ lịch sử cấp tiền
        var danhSach = await db.TienDauCas
            .AsNoTracking()
            .Include(x => x.NhanVienCapTien)
            .Include(x => x.NhanVienNhanTien)
            .Include(x => x.NhanVienHuy)
            .Where(x => x.MaCa == shift.MaCa)
            .OrderBy(x => x.Loai)
            .ThenBy(x => x.ThoiGian)
            .ThenBy(x => x.MaTDC)
            .ToListAsync();
        // 14.6. Tính số dư tiền mặt
        result.SoDuTienMat = await CalculateCashBalance(
            shift.MaCa,
            result.Shift.TongTienCap);
        // 14.7. Chuyển dữ liệu sang DTO
        result.DanhSachCapTien = [.. danhSach
            .Select(x => new POSInitialCashDTO
            {
                MaTDC = x.MaTDC,
                MaCa = x.MaCa,
                Loai = x.Loai,
                SoTien = x.SoTien,
                MaNVCapTien = x.MaNVCapTien,
                TenNVCapTien =
                    x.NhanVienCapTien?.HoTen ??
                    x.MaNVCapTien,
                MaNVNhanTien = x.MaNVNhanTien,
                TenNVNhanTien =
                    x.NhanVienNhanTien?.HoTen ??
                    x.MaNVNhanTien,
                ThoiGian = x.ThoiGian,
                GhiChu = x.GhiChu,
                TrangThai = x.TrangThai,
                MaNVHuy = x.MaNVHuy,
                TenNVHuy =
                    x.NhanVienHuy?.HoTen ??
                    x.MaNVHuy,
                ThoiGianHuy = x.ThoiGianHuy,
                LyDoHuy = x.LyDoHuy,
                CanCancel =
                    canOperate &&
                    x.TrangThai == 1 &&
                    (x.Loai == 0 || x.Loai == 1) &&
                    result.SoDuTienMat.HasValue &&
                    result.SoDuTienMat.Value - x.SoTien >= 0m
            })];
        // 14.8. Xác định quyền hiển thị nút bổ sung
        // Người xác nhận sẽ được kiểm tra quyền khi submit.
        result.CanSupplement = canOperate;
        // 14.9. Lấy giao dịch vừa bổ sung hoặc hủy
        if (!string.IsNullOrWhiteSpace(maGiaoDich))
        {
            result.GiaoDich = result.DanhSachCapTien
                .FirstOrDefault(x => x.MaTDC == maGiaoDich);
        }
        return result;
    }
    // ======================================================
    // 15. API LẤY LỊCH SỬ CẤP TIỀN
    // ======================================================
    [HttpGet("initial-cash/{maCa}")]
    public async Task<IActionResult> GetInitialCash(
        string maCa)
    {
        // 15.1. Kiểm tra phiên đăng nhập
        var context = await GetContext();
        if (context == null)
        {
            return Error(
                401,
                "INVALID_SESSION",
                "Phiên đăng nhập POS không hợp lệ!");
        }
        var (nv, st, pos, rights) = context.Value;
        // 15.2. Kiểm tra quyền bán hàng
        if (!rights.CanViewShifts)
        {
            return Error(
                403,
                "NO_PERMISSION",
                "Bạn không có quyền truy cập nghiệp vụ bán hàng!");
        }
        // 15.3. Kiểm tra mã ca
        if (string.IsNullOrWhiteSpace(maCa) ||
            maCa.Trim().Length > 50)
        {
            return Error(
                400,
                "INVALID_SHIFT_CODE",
                "Mã ca bán hàng không hợp lệ!");
        }
        // 15.4. Đọc dữ liệu từ cùng một snapshot
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead);
        // 15.5. Tìm ca thuộc phạm vi truy cập
        var shift = await Scope(nv, st, pos, rights.CanManageShifts)
            .SingleOrDefaultAsync(c => c.MaCa == maCa.Trim());
        if (shift == null)
        {
            return Error(
                404,
                "SHIFT_NOT_FOUND",
                "Không tìm thấy ca bán hàng!");
        }
        // 15.6. Lấy toàn bộ lịch sử cấp tiền
        // Cho phép xem cả ca đang mở và ca đã đóng.
        var result = await DescribeInitialCash(
            nv,
            rights,
            shift);
        if (!result.Success)
        {
            return Conflict(result);
        }
        // 15.7. Hoàn thành đọc dữ liệu
        await transaction.CommitAsync();
        return Ok(result);
    }
    // ======================================================
    // 16. SINH MÃ GIAO DỊCH BỔ SUNG TIỀN
    // ======================================================
    private async Task<string?> GenerateSupplementCode(
        string maCa)
    {
        // 16.1. Tiền tố mã giao dịch
        string prefix = maCa + "-BS-";
        // 16.2. Lấy toàn bộ mã giao dịch bổ sung
        // Bao gồm cả giao dịch đã hủy.
        var danhSachMa = await db.TienDauCas
            .AsNoTracking()
            .Where(x =>
                x.MaCa == maCa &&
                x.Loai == 1)
            .Select(x => x.MaTDC)
            .ToListAsync();
        // 16.3. Tìm số thứ tự lớn nhất
        int max = 0;
        foreach (var ma in danhSachMa)
        {
            if (!ma.StartsWith(
                    prefix,
                    StringComparison.Ordinal))
            {
                return null;
            }
            var suffix = ma[prefix.Length..];
            if (suffix.Length != 3 ||
                !int.TryParse(suffix, out int number) ||
                number < 1 ||
                number > 999)
            {
                return null;
            }
            if (number > max)
            {
                max = number;
            }
        }
        // 16.4. Kiểm tra giới hạn số lần bổ sung
        if (max >= 999)
        {
            return null;
        }
        // 16.5. Sinh mã mới
        // Không sử dụng lại mã của giao dịch đã hủy.
        return FormattableString.Invariant(
            $"{prefix}{max + 1:D3}");
    }
    // ======================================================
    // 17. API BỔ SUNG TIỀN ĐẦU CA
    // ======================================================
    [HttpPost("initial-cash/supplement")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SupplementInitialCash(
        [FromBody] POSSupplementInitialCashRequest request)
    {
        // 17.1. Kiểm tra phiên đăng nhập
        var context = await GetContext();
        if (context == null)
        {
            return Error(
                401,
                "INVALID_SESSION",
                "Phiên đăng nhập POS không hợp lệ!");
        }
        var (nv, st, pos, rights) = context.Value;
        // 17.2. Kiểm tra quyền bán hàng
        if (!rights.CanViewShifts)
        {
            return Error(
                403,
                "NO_PERMISSION",
                "Bạn không có quyền thực hiện nghiệp vụ bán hàng!");
        }
        // 17.3. Kiểm tra số tiền bổ sung
        if (request.SoTien is not decimal money ||
            money <= 0m ||
            money > 9999999999999999m ||
            money != decimal.Truncate(money))
        {
            return Error(
                400,
                "INVALID_AMOUNT",
                "Số tiền bổ sung phải là số nguyên lớn hơn 0!");
        }
        // 17.4. Kiểm tra mã ca
        if (string.IsNullOrWhiteSpace(request.MaCa) ||
            request.MaCa.Trim().Length > 50)
        {
            return Error(
                400,
                "INVALID_SHIFT_CODE",
                "Mã ca bán hàng không hợp lệ!");
        }
        // 17.5. Khởi tạo transaction
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);
        try
        {
            // 17.6. Khóa và kiểm tra ca bán hàng
            var shift = await LockShift(
                request.MaCa.Trim(), nv, st, pos, rights.CanManageShifts);
            if (shift == null)
            {
                return Error(
                    404,
                    "SHIFT_NOT_FOUND",
                    "Không tìm thấy ca bán hàng!");
            }
            // 17.7. Không cho phép bổ sung khi đã đóng ca
            if (shift.TrangThai != 1 || shift.ThoiGianDong != null)
            {
                return Error(
                    409,
                    "SHIFT_CLOSED",
                    "Không thể bổ sung tiền vì ca đã đóng!");
            }
            // 17.8. Xác thực nhân viên cấp tiền
            var (employee, authCode, authMessage) =
                await AuthorizeEmployee(
                    request.XacNhan,
                    st,
                    "POS_BH_BOSUNGTIENDAUCA");
            if (employee == null)
            {
                return Error(
                    403,
                    authCode,
                    authMessage);
            }
            if (employee.MaNV == nv || employee.MaNV == shift.MaNV)
            {
                return Error(403, "SELF_AUTHORIZATION_NOT_ALLOWED",
                    "Người xác nhận phải khác người thao tác và người mở ca!");
            }
            // 17.9. Kiểm tra dữ liệu tiền đầu ca hiện tại
            var current = await Describe(
                nv,
                rights,
                shift);
            if (!current.Success || current.Shift == null)
            {
                return Conflict(current);
            }
            // 17.10. Kiểm tra giới hạn tổng tiền cấp
            if (current.Shift.TongTienCap + money >
                9999999999999999m)
            {
                return Error(
                    400,
                    "CASH_TOTAL_LIMIT",
                    "Tổng tiền cấp vượt quá giới hạn cho phép!");
            }
            // 17.11. Sinh mã giao dịch bổ sung
            var maTDC = await GenerateSupplementCode(
                shift.MaCa);
            if (maTDC == null)
            {
                return Error(
                    409,
                    "SUPPLEMENT_CODE_UNAVAILABLE",
                    "Không thể tạo mã giao dịch bổ sung tiền!");
            }
            // 17.12. Khởi tạo giao dịch bổ sung
            var giaoDich = new TienDauCa
            {
                MaTDC = maTDC,
                MaCa = shift.MaCa,
                Loai = 1,
                SoTien = money,
                MaNVCapTien = employee.MaNV,
                MaNVNhanTien = shift.MaNV,
                ThoiGian = GetVietnamTime(),
                GhiChu = string.IsNullOrWhiteSpace(request.GhiChu)
                    ? null
                    : request.GhiChu.Trim(),
                TrangThai = 1,
                MaNVHuy = null,
                ThoiGianHuy = null,
                LyDoHuy = null
            };
            // 17.13. Kiểm tra giao dịch trước khi lưu
            var loi = ValidateCashRecord(
                shift,
                giaoDich);
            if (loi != null)
            {
                return Error(
                    400,
                    "INVALID_CASH_RECORD",
                    loi);
            }
            // 17.14. Thêm giao dịch mới
            db.TienDauCas.Add(giaoDich);
            await db.SaveChangesAsync();
            // 17.15. Lấy dữ liệu sau khi bổ sung
            var result = await DescribeInitialCash(
                nv,
                rights,
                shift,
                giaoDich.MaTDC);
            if (!result.Success)
            {
                await transaction.RollbackAsync();
                return Conflict(result);
            }
            // 17.16. Hoàn thành transaction
            await transaction.CommitAsync();
            result.Code = "SUPPLEMENT_SUCCESS";
            result.Message = "Bổ sung tiền đầu ca thành công!";
            return Ok(result);
        }
        // 17.17. Xử lý lỗi giao dịch đồng thời
        catch (Exception ex)
            when (IsConcurrencyError(ex))
        {
            await transaction.RollbackAsync();
            return Error(
                409,
                "CONCURRENT_TRANSACTION",
                "Dữ liệu ca vừa thay đổi. " +
                "Vui lòng tải lại và thực hiện lại!");
        }
        // 17.18. Xử lý lỗi Database
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return Error(
                500,
                "SUPPLEMENT_SAVE_FAILED",
                "Không thể lưu giao dịch bổ sung tiền!");
        }
        catch (PostgresException)
        {
            await transaction.RollbackAsync();
            return Error(
                500,
                "SUPPLEMENT_DATABASE_ERROR",
                "Không thể thực hiện giao dịch bổ sung tiền!");
        }
    }
    // ======================================================
    // 18. API HỦY TIỀN ĐẦU CA
    // ======================================================
    [HttpPost("initial-cash/cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelInitialCash(
        [FromBody] POSCancelInitialCashRequest request)
    {
        // 18.1. Kiểm tra phiên đăng nhập
        var context = await GetContext();
        if (context == null)
        {
            return Error(
                401,
                "INVALID_SESSION",
                "Phiên đăng nhập POS không hợp lệ!");
        }
        var (nv, st, pos, rights) = context.Value;
        // 18.2. Kiểm tra quyền bán hàng
        if (!rights.CanViewShifts)
        {
            return Error(
                403,
                "NO_PERMISSION",
                "Bạn không có quyền thực hiện nghiệp vụ bán hàng!");
        }
        // 18.3. Kiểm tra mã ca bán hàng
        if (string.IsNullOrWhiteSpace(request.MaCa) ||
            request.MaCa.Trim().Length > 50)
        {
            return Error(
                400,
                "INVALID_SHIFT_CODE",
                "Mã ca bán hàng không hợp lệ!");
        }
        // 18.4. Kiểm tra mã giao dịch cấp tiền
        if (string.IsNullOrWhiteSpace(request.MaTDC) ||
            request.MaTDC.Trim().Length > 57)
        {
            return Error(
                400,
                "INVALID_CASH_CODE",
                "Mã giao dịch cấp tiền không hợp lệ!");
        }
        // 18.5. Kiểm tra lý do hủy
        if (string.IsNullOrWhiteSpace(request.LyDoHuy))
        {
            return Error(
                400,
                "CANCEL_REASON_REQUIRED",
                "Vui lòng nhập lý do hủy tiền!");
        }
        // 18.6. Khởi tạo transaction
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);
        try
        {
            // 18.7. Khóa và kiểm tra ca bán hàng
            var shift = await LockShift(
                request.MaCa.Trim(), nv, st, pos, rights.CanManageShifts);
            if (shift == null)
            {
                return Error(
                    404,
                    "SHIFT_NOT_FOUND",
                    "Không tìm thấy ca bán hàng!");
            }
            // 18.8. Không cho phép hủy khi đã đóng ca
            if (shift.TrangThai != 1 || shift.ThoiGianDong != null)
            {
                return Error(
                    409,
                    "SHIFT_CLOSED",
                    "Không thể hủy tiền vì ca bán hàng đã đóng!");
            }
            // 18.9. Tìm giao dịch cần hủy
            var giaoDich = await db.TienDauCas
                .FirstOrDefaultAsync(x =>
                    x.MaTDC == request.MaTDC.Trim() &&
                    x.MaCa == shift.MaCa);
            if (giaoDich == null)
            {
                return Error(
                    404,
                    "CASH_RECORD_NOT_FOUND",
                    "Không tìm thấy giao dịch cấp tiền!");
            }
            // 18.10. Kiểm tra loại giao dịch
            // Cho phép hủy cả đầu ca và bổ sung.
            if (giaoDich.Loai != 0 &&
                giaoDich.Loai != 1)
            {
                return Error(
                    400,
                    "INVALID_CASH_TYPE",
                    "Loại giao dịch cấp tiền không hợp lệ!");
            }
            // 18.11. Không cho phép hủy lại
            if (giaoDich.TrangThai != 1)
            {
                return Error(
                    409,
                    "CASH_ALREADY_CANCELLED",
                    "Giao dịch không còn hiệu lực hoặc đã bị hủy!");
            }
            // 18.12. Xác thực nhân viên xác nhận hủy
            var (employee, authCode, authMessage) =
                await AuthorizeEmployee(
                    request.XacNhan,
                    st,
                    "POS_BH_HUYTIENDAUCA");
            if (employee == null)
            {
                return Error(
                    403,
                    authCode,
                    authMessage);
            }
            if (employee.MaNV == nv || employee.MaNV == shift.MaNV)
            {
                return Error(403, "SELF_AUTHORIZATION_NOT_ALLOWED",
                    "Người xác nhận phải khác người thao tác và người mở ca!");
            }
            // 18.13. Kiểm tra dữ liệu cấp tiền hiện tại
            var current = await Describe(
                nv,
                rights,
                shift);
            if (!current.Success || current.Shift == null)
            {
                return Conflict(current);
            }
            // 18.14. Tính số dư tiền mặt trước khi hủy
            decimal soDuTienMat = await CalculateCashBalance(
                shift.MaCa,
                current.Shift.TongTienCap);
            // 18.15. Tính số dư tiền mặt sau khi hủy
            decimal soDuSauHuy =
                soDuTienMat - giaoDich.SoTien;
            // 18.16. Không cho phép số dư tiền mặt bị âm
            if (soDuSauHuy < 0m)
            {
                return Error(
                    409,
                    "INSUFFICIENT_CASH_BALANCE",
                    "Không thể hủy giao dịch vì số dư tiền mặt " +
                    "sau khi hủy sẽ bị âm!");
            }
            // 18.17. Cập nhật trạng thái giao dịch
            // Không xóa bản ghi.
            // Không thay đổi thông tin cấp tiền ban đầu.
            giaoDich.TrangThai = 0;
            giaoDich.MaNVHuy = employee.MaNV;
            giaoDich.ThoiGianHuy = GetVietnamTime();
            giaoDich.LyDoHuy = request.LyDoHuy.Trim();
            // 18.18. Kiểm tra dữ liệu sau khi cập nhật
            var loi = ValidateCashRecord(
                shift,
                giaoDich);
            if (loi != null)
            {
                return Error(
                    400,
                    "INVALID_CASH_RECORD",
                    loi);
            }
            // 18.19. Lưu dữ liệu hủy
            await db.SaveChangesAsync();
            // 18.20. Lấy thông tin ca sau khi hủy
            var result = await DescribeInitialCash(
                nv,
                rights,
                shift,
                giaoDich.MaTDC);
            if (!result.Success)
            {
                await transaction.RollbackAsync();
                return Conflict(result);
            }
            // 18.21. Kiểm tra lại số dư sau khi hủy
            if (!result.SoDuTienMat.HasValue ||
                result.SoDuTienMat.Value < 0m)
            {
                await transaction.RollbackAsync();
                return Error(
                    409,
                    "INVALID_CASH_BALANCE",
                    "Số dư tiền mặt sau khi hủy không hợp lệ!");
            }
            // 18.22. Hoàn thành transaction
            await transaction.CommitAsync();
            result.Code = "CANCEL_SUCCESS";
            result.Message = "Hủy giao dịch cấp tiền thành công!";
            return Ok(result);
        }
        // 18.23. Xử lý lỗi giao dịch đồng thời
        catch (Exception ex)
            when (IsConcurrencyError(ex))
        {
            await transaction.RollbackAsync();
            return Error(
                409,
                "CONCURRENT_TRANSACTION",
                "Dữ liệu ca vừa thay đổi. " +
                "Vui lòng tải lại và thực hiện lại!");
        }
        // 18.24. Xử lý lỗi Database
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return Error(
                500,
                "CANCEL_SAVE_FAILED",
                "Không thể lưu giao dịch hủy tiền!");
        }
        catch (PostgresException)
        {
            await transaction.RollbackAsync();
            return Error(
                500,
                "CANCEL_DATABASE_ERROR",
                "Không thể thực hiện giao dịch hủy tiền!");
        }
    }
    // ======================================================
    // 19. KIỂM TRA LỖI GIAO DỊCH ĐỒNG THỜI
    // ======================================================
    private static bool IsConcurrencyError(
        Exception exception)
    {
        // 19.1. Kiểm tra lỗi concurrency của EF Core
        if (exception is DbUpdateConcurrencyException)
        {
            return true;
        }
        // 19.2. Tìm lỗi PostgreSQL
        Exception? current = exception;
        while (current != null)
        {
            if (current is PostgresException pg)
            {
                // 19.3. Kiểm tra mã lỗi PostgreSQL
                return pg.SqlState ==
                           PostgresErrorCodes.SerializationFailure ||
                       pg.SqlState ==
                           PostgresErrorCodes.DeadlockDetected ||
                       pg.SqlState ==
                           PostgresErrorCodes.UniqueViolation;
            }
            current = current.InnerException;
        }
        return false;
    }
    // Phạm vi lấy từ POS đã kiểm tra trong GetContext, không nhận MaST từ client.
    private IQueryable<CaBanHang> Scope(string nv, string st, string pos, bool manager)
        => db.CaBanHangs.AsNoTracking().Where(c => c.MaST == st &&
            (manager || (c.MaNV == nv && c.MaPOS == pos)));

    [HttpGet("list")]
    public async Task<IActionResult> ListShifts([FromQuery] POSShiftFilterDTO filter)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ!");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanViewShifts) return Error(403, "NO_PERMISSION", "Không có quyền xem ca!");
        if (filter.TuNgay > filter.DenNgay || filter.TrangThai is not (null or 0 or 1) ||
            filter.Trang < 1 || filter.SoDong is < 1 or > 100 ||
            (long)(filter.Trang - 1) * filter.SoDong > int.MaxValue)
            return Error(400, "INVALID_FILTER", "Bộ lọc hoặc phân trang không hợp lệ!");

        bool manager = rights.CanManageShifts;
        filter.MaNV = manager ? filter.MaNV?.Trim() : nv;
        filter.MaPOS = manager ? filter.MaPOS?.Trim() : pos;
        filter.MaCa = filter.MaCa?.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var scope = Scope(nv, st, pos, manager);
        var query = scope;
        if (filter.TuNgay is DateOnly fromDate)
        {
            var start = fromDate.ToDateTime(TimeOnly.MinValue);
            query = query.Where(c => c.ThoiGianMo >= start);
        }
        if (filter.DenNgay is DateOnly endDate && endDate < DateOnly.MaxValue)
        {
            var end = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(c => c.ThoiGianMo < end);
        }
        if (!string.IsNullOrEmpty(filter.MaNV)) query = query.Where(c => c.MaNV == filter.MaNV);
        if (!string.IsNullOrEmpty(filter.MaPOS)) query = query.Where(c => c.MaPOS == filter.MaPOS);
        if (!string.IsNullOrEmpty(filter.MaCa)) query = query.Where(c => c.MaCa.Contains(filter.MaCa));
        if (filter.TrangThai is int status) query = query.Where(c => c.TrangThai == status);

        var total = await query.CountAsync();
        filter.Trang = Math.Min(filter.Trang, Math.Max(1, (int)Math.Ceiling(total / (double)filter.SoDong)));
        var page = await query.OrderByDescending(c => c.ThoiGianMo).ThenByDescending(c => c.MaCa)
            .Skip((filter.Trang - 1) * filter.SoDong).Take(filter.SoDong).ToListAsync();
        var employees = await db.NhanViens.AsNoTracking()
            .Where(n => n.MaNV == nv || scope.Any(c => c.MaNV == n.MaNV))
            .OrderBy(n => n.HoTen).Select(n => new POSShiftEmployeeDTO
            { MaNV = n.MaNV, HoTen = n.HoTen ?? n.MaNV }).ToListAsync();
        var terminals = await db.POS.AsNoTracking().Where(p => p.MaST == st && (manager || p.MaPOS == pos))
            .OrderBy(p => p.MaPOS).Select(p => new POSShiftTerminalDTO
            { MaST = p.MaST, MaPOS = p.MaPOS, TenPOS = p.TenPOS ?? p.MaPOS }).ToListAsync();
        var rows = await BuildRows(page, nv, st, pos);
        var result = new POSShiftListResponse
        {
            Success = true, Code = "OK", Permissions = rights,
            MaST = st, TenST = await db.SieuThis.Where(s => s.MaST == st).Select(s => s.TenST).SingleAsync() ?? st,
            MaNV = nv, HoTen = employees.First(n => n.MaNV == nv).HoTen,
            MaPOS = pos, TenPOS = terminals.First(p => p.MaPOS == pos).TenPOS,
            GioiHanNhanVien = !manager, GioiHanPOS = !manager,
            DanhSachNhanVien = employees, DanhSachPOS = terminals,
            DanhSachCaBanHang = rows.Select(r => r.Item).ToList(),
            BoLoc = filter, Trang = filter.Trang, SoDong = filter.SoDong, TongSoCa = total
        };
        await tx.CommitAsync();
        return Ok(result);
    }

    [HttpGet("details/{maCa}")]
    public async Task<IActionResult> Details(string maCa)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ!");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanViewShifts) return Error(403, "NO_PERMISSION", "Không có quyền xem ca!");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var shift = await Scope(nv, st, pos, rights.CanManageShifts)
            .SingleOrDefaultAsync(c => c.MaCa == maCa);
        if (shift == null) return Error(404, "SHIFT_NOT_FOUND", "Không tìm thấy ca bán hàng!");
        var cash = await DescribeInitialCash(nv, rights, shift);
        if (!cash.Success) return Conflict(cash);
        var (item, finance) = (await BuildRows([shift], nv, st, pos)).Single();
        var result = new POSShiftDetailsResponse
        {
            Success = true, Code = "OK", Permissions = rights, NextScreen = "ShiftDetails",
            ShiftStatus = shift.TrangThai == 1 ? "ACTIVE_SHIFT" : "CLOSED_SHIFT",
            Shift = cash.Shift, ChiTietCa = item, TaiChinh = finance,
            DanhSachCapTien = cash.DanhSachCapTien, SoDuTienMat = finance.TienMat,
            CanSupplement = cash.CanSupplement,
            CanhBaoSoDu = !finance.TienMatHopLe ? "Số dư tiền mặt đang âm." :
                !finance.TienCuoiCaHopLe ? "Tiền cuối ca đang âm." : null
        };
        await tx.CommitAsync();
        return Ok(result);
    }

    // Truy vấn theo cả trang để tránh lặp truy vấn cho từng ca.
    private async Task<List<(POSShiftListItemDTO Item, POSShiftFinancialDTO Finance)>> BuildRows(
        List<CaBanHang> shifts, string nv, string st, string pos)
    {
        if (shifts.Count == 0) return [];
        var ids = shifts.Select(c => c.MaCa).ToArray();
        var staff = shifts.Select(c => c.MaNV).Distinct().ToArray();
        var names = await db.NhanViens.Where(n => staff.Contains(n.MaNV))
            .ToDictionaryAsync(n => n.MaNV, n => n.HoTen);
        var terminals = await db.POS.Where(p => p.MaST == st).ToDictionaryAsync(p => p.MaPOS, p => p.TenPOS);
        var store = await db.SieuThis.Where(s => s.MaST == st).Select(s => s.TenST).SingleAsync();
        var cash = (await db.TienDauCas.AsNoTracking().Where(x => ids.Contains(x.MaCa)).ToListAsync())
            .ToLookup(x => x.MaCa);
        var invoices = db.HoaDons.AsNoTracking().Where(h => ids.Contains(h.MaCa!));
        var bills = (await invoices.Select(h => new { h.MaCa, h.MaHD, h.TrangThai, h.TienThua, h.TongTienThanhToan })
            .ToListAsync()).ToLookup(h => h.MaCa);
        var payments = (await db.ChiTietThanhToans.AsNoTracking()
            .Where(p => invoices.Any(h => h.MaHD == p.MaHD))
            .Select(p => new { p.MaHD, p.MaPTTT, p.SoTienThanhToan }).ToListAsync()).ToLookup(p => p.MaHD);
        var returns = (await db.TraHangs.AsNoTracking().Where(t => ids.Contains(t.MaCa!))
            .Select(t => new { t.MaCa, t.TongTienTra }).ToListAsync()).ToLookup(t => t.MaCa);
        var rows = new List<(POSShiftListItemDTO, POSShiftFinancialDTO)>();
        foreach (var c in shifts)
        {
            var logs = cash[c.MaCa].ToList();
            var active = logs.Where(x => x.TrangThai == 1).ToList();
            var initial = logs.Where(x => x.Loai == 0).ToList();
            var paid = bills[c.MaCa].Where(h => h.TrangThai is 1 or 2 or 3).ToList();
            var f = new POSShiftFinancialDTO
            {
                TienDauCa = active.Where(x => x.Loai == 0).Sum(x => x.SoTien),
                TienBoSung = active.Where(x => x.Loai == 1).Sum(x => x.SoTien),
                TongTienHuy = logs.Where(x => x.TrangThai == 0).Sum(x => x.SoTien),
                TongTienThanhToan = paid.Sum(h => h.TongTienThanhToan ?? 0m),
                TongTienThua = paid.Sum(h => h.TienThua ?? 0m),
                TienTraHang = returns[c.MaCa].Sum(t => t.TongTienTra ?? 0m),
                LoiTienDauCa = initial.Count != 1 || initial[0].MaTDC != c.MaCa + "-DC-001" ||
                    initial[0].MaNVCapTien != c.MaNV ? "Tiền đầu ca không hợp lệ!" :
                    logs.Select(x => ValidateCashRecord(c, x)).FirstOrDefault(e => e != null)
            };
            foreach (var bill in paid)
            {
                decimal sum = 0m, points = 0m;
                foreach (var p in payments[bill.MaHD])
                {
                    var value = p.SoTienThanhToan;
                    sum += value;
                    switch (p.MaPTTT?.Trim().ToUpperInvariant())
                    {
                        case "TIENMAT": f.TienThanhToanTienMat += value; break;
                        case "COD": f.TienThanhToanCOD += value; break;
                        case "CHUYENKHOAN": f.TienThanhToanChuyenKhoan += value; break;
                        case "MOMO": f.TienThanhToanMomo += value; break;
                        case "DIEMTHUONG": points += value; break;
                        default: f.TienThanhToanKhac += value; break;
                    }
                }
                var header = bill.TongTienThanhToan ?? 0m;
                var delta = header == sum ? 0m : header - (sum - points);
                if (delta != 0m)
                {
                    f.SoDonChenhLech++;
                    f.ChenhLechThanhToan += Math.Abs(delta);
                }
            }
            rows.Add((new POSShiftListItemDTO
            {
                MaCa = c.MaCa, MaST = st, TenST = store ?? st, MaPOS = c.MaPOS,
                TenPOS = terminals.GetValueOrDefault(c.MaPOS) ?? c.MaPOS,
                MaNV = c.MaNV, HoTen = names.GetValueOrDefault(c.MaNV) ?? c.MaNV,
                TrangThai = c.TrangThai, ThoiGianMo = c.ThoiGianMo, ThoiGianDong = c.ThoiGianDong,
                TienDauCa = f.TienDauCa, TienBoSung = f.TienBoSung, TongTienCap = f.TongTienCap,
                TongTienHuy = f.TongTienHuy, SoLanHuy = logs.Count(x => x.TrangThai == 0),
                SoLanBoSung = active.Count(x => x.Loai == 1), TienCuoiCa = c.TienCuoiCa,
                TongTienBan = c.TongTienBan, TongTienTra = f.TienTraHang, SoDuTienMat = f.TienMat,
                TienCuoiCaThucTe = f.TienCuoiCa, TienBanHangThucTe = f.TienBanHang,
                TongSoDonHang = bills[c.MaCa].Count(), SoDonDaThanhToan = paid.Count,
                TongSoPhieuTraHang = returns[c.MaCa].Count(), LaCaCuaToi = c.MaNV == nv,
                LaCaCuaPOSHienTai = c.MaPOS == pos, DuLieuTaiChinhHopLe = f.DuLieuTaiChinhHopLe
            }, f));
        }
        return rows;
    }

    [HttpGet("payment-methods")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PaymentMethods([FromQuery] bool settings = false)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ.");
        var (nv, st, pos, rights) = context.Value;
        if (settings ? !rights.CanViewPaymentSettings : !rights.CanSell)
            return Error(403, "NO_PERMISSION", "Bạn không có quyền truy cập chức năng này.");
        // Danh mục lấy từ PTTHANHTOAN đã đồng bộ trên POS.
        return Ok(new { success = true, st, pos, nv,
            canSave = settings && rights.CanSavePaymentSettings });
    }

    public sealed record CancelOrderRequest(string MaCa, POSShiftAuthorizationDTO XacNhan);

    [HttpPost("authorize-cancel-order")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AuthorizeCancelOrder([FromBody] CancelOrderRequest request)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ.");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell) return Error(403, "NO_PERMISSION", "Bạn không có quyền bán hàng.");
        var (approver, code, message) = await AuthorizeEmployee(
            request.XacNhan, st, "POS_BH_HUYDONDANGBAN");
        if (approver == null) return Error(403, code, message);
        if (approver.MaNV == nv) return Error(403, "SELF_APPROVAL", "Cần nhân viên khác xác nhận.");
        if (!await Scope(nv, st, pos, false).AnyAsync(c => c.MaCa == request.MaCa &&
                c.TrangThai == 1 && c.ThoiGianDong == null))
            return Error(409, "SHIFT_CHANGED", "Ca bán hàng không còn hoạt động.");
        return Ok(new { success = true });
    }

    public sealed record CancelSoldOrderRequest(string MaCa, string MaHD, POSShiftAuthorizationDTO XacNhan);

    [HttpPost("authorize-cancel-sold-order")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AuthorizeCancelSoldOrder([FromBody] CancelSoldOrderRequest request)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ.");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell) return Error(403, "NO_PERMISSION", "Bạn không có quyền bán hàng.");
        var (approver, code, message) = await AuthorizeEmployee(
            request.XacNhan, st, "POS_BH_HUYDONDABAN");
        if (approver == null) return Error(403, code, message);
        if (approver.MaNV == nv) return Error(403, "SELF_APPROVAL", "Cần nhân viên khác xác nhận.");
        // Chỉ kiểm tra người duyệt. Nghiệp vụ hủy thực tế phải xác thực lại trong giao dịch.
        var shifts = Scope(nv, st, pos, false);
        if (!await db.HoaDons.AsNoTracking().AnyAsync(h =>
            h.MaHD == request.MaHD && h.MaCa == request.MaCa &&
            (h.TrangThai == 1 || h.TrangThai == 2 || h.TrangThai == 3) &&
            shifts.Any(c => c.MaCa == h.MaCa)))
            return Error(404, "SOLD_ORDER_NOT_FOUND", "Không tìm thấy đơn đã bán trong phạm vi POS.");
        return Ok(new { success = true, request.MaHD, request.MaCa, cancelled = false });
    }

    public sealed record RemoveItemRequest(string MaCa, string MaSP, POSShiftAuthorizationDTO XacNhan);

    [HttpPost("authorize-remove-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AuthorizeRemoveItem([FromBody] RemoveItemRequest request)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ.");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell) return Error(403, "NO_PERMISSION", "Bạn không có quyền bán hàng.");
        var (approver, code, message) = await AuthorizeEmployee(
            request.XacNhan, st, "POS_BH_HUYSANPHAM");
        if (approver == null) return Error(403, code, message);
        if (approver.MaNV == nv) return Error(403, "SELF_APPROVAL", "Cần nhân viên khác xác nhận.");
        if (!await Scope(nv, st, pos, false).AnyAsync(c => c.MaCa == request.MaCa &&
                c.TrangThai == 1 && c.ThoiGianDong == null))
            return Error(409, "SHIFT_CHANGED", "Ca bán hàng không còn hoạt động.");
        if (!await db.SanPhamTonKhos.AnyAsync(t => t.MaST == st && t.MaSP == request.MaSP))
            return Error(404, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm tại siêu thị.");
        return Ok(new { success = true });
    }

    public sealed record QuantityApproval(string MaCa, string MaSP, decimal SoLuongCu,
        decimal SoLuongMoi, POSShiftAuthorizationDTO XacNhan);

    [HttpPost("authorize-quantity")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AuthorizeQuantity([FromBody] QuantityApproval request)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ!");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell) return Error(403, "NO_PERMISSION", "Bạn không có quyền bán hàng.");
        if (request.SoLuongMoi >= request.SoLuongCu || request.SoLuongMoi is <= 0 or > 9999 || request.SoLuongCu is <= 0 or > 9999 ||
            request.SoLuongMoi != decimal.Round(request.SoLuongMoi, 3))
            return Error(400, "INVALID_QUANTITY", "Số lượng không hợp lệ.");
        var unit = await db.SanPhams.AsNoTracking()
            .Where(s => s.MaSP == request.MaSP && db.SanPhamTonKhos.Any(t =>
                t.MaSP == s.MaSP && t.MaST == st && t.TrangThaiKinhDoanh == 1))
            .Select(s => s.DonViTinh).FirstOrDefaultAsync();
        if (unit == null) return Error(404, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");
        if (unit.Trim().ToLowerInvariant() is not ("kg" or "kilogram" or "ký" or "kí") &&
            decimal.Truncate(request.SoLuongMoi) != request.SoLuongMoi)
            return Error(400, "INVALID_QUANTITY", "Vui lòng nhập số nguyên.");
        var (approver, code, message) = await AuthorizeEmployee(request.XacNhan, st,
            "POS_BH_GIAMSOLUONG");
        if (approver == null) return Error(403, code, message);
        if (approver.MaNV == nv) return Error(403, "SELF_APPROVAL", "Cần nhân viên khác xác nhận.");
        if (!await Scope(nv, st, pos, false).AnyAsync(c => c.MaCa == request.MaCa &&
            c.TrangThai == 1 && c.ThoiGianDong == null))
            return Error(409, "SHIFT_CHANGED", "Ca không còn hoạt động.");
        return Ok(new { success = true });
    }

    public sealed record CloseRequest(string MaCa, string? Preview);

    // So sánh các số liệu đã hiển thị với số liệu đọc lại khi khóa ca.
    private static string PreviewKey(POSShiftListItemDTO item, POSShiftFinancialDTO f) =>
        System.Text.Json.JsonSerializer.Serialize(new decimal[] {
            item.TongSoDonHang, f.TienDauCa, f.TienBoSung, f.TongTienHuy,
            f.TongTienCap, f.TienBanHang, f.TienTraHang, f.TienCuoiCa,
            f.TienThanhToanOnline, f.TienMat
        });

    [HttpGet("close-preview/{maCa}")]
    public async Task<IActionResult> ClosePreview(string maCa)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ!");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell) return Error(403, "NO_PERMISSION", "Bạn không có quyền bán hàng!");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var shift = await Scope(nv, st, pos, false).SingleOrDefaultAsync(c => c.MaCa == maCa);
        if (shift == null) return Error(404, "SHIFT_NOT_FOUND", "Không tìm thấy ca của bạn tại POS này.");
        if (shift.TrangThai != 1 || shift.ThoiGianDong != null)
            return Error(409, "SHIFT_CLOSED", "Ca đã đóng.");
        var (item, f) = (await BuildRows([shift], nv, st, pos)).Single();
        await tx.CommitAsync();
        return Ok(new {
            success = true, item.MaCa, item.TenST, item.TenPOS, item.HoTen, item.ThoiGianMo,
            item.TongSoDonHang, taiChinh = f, preview = PreviewKey(item, f)
        });
    }

    [HttpPost("close")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close([FromBody] CloseRequest request)
    {
        var context = await GetContext();
        if (context == null) return Error(401, "INVALID_SESSION", "Phiên POS không hợp lệ!");
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell) return Error(403, "NO_PERMISSION", "Bạn không có quyền bán hàng!");
        if (string.IsNullOrWhiteSpace(request.MaCa) || request.MaCa.Length > 50)
            return Error(400, "INVALID_SHIFT_CODE", "Mã ca không hợp lệ!");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            // Chỉ cho phép chủ ca tại chính máy POS đã mở ca.
            var shift = await LockShift(request.MaCa.Trim(), nv, st, pos, false);
            if (shift == null) return Error(404, "SHIFT_NOT_FOUND", "Không tìm thấy ca của bạn trên POS này!");
            if (shift.TrangThai != 1 || shift.ThoiGianDong != null)
                return Error(409, "SHIFT_CLOSED", "Ca đã đóng. Vui lòng tải lại màn hình.");
            if (await OpenWallet(shift.MaCa)) return Error(409,"WALLET_PENDING","Còn giao dịch MoMo chưa đối soát.");
            var (summary, finance) = (await BuildRows([shift], nv, st, pos)).Single();
            if (request.Preview != PreviewKey(summary, finance))
                return Error(409, "SHIFT_CHANGED", "Số liệu đã thay đổi. Hãy mở lại popup và đối chiếu trước khi đóng ca.");
            if (!finance.DuLieuTaiChinhHopLe)
                return Error(409, "INVALID_BALANCE", finance.LoiTienDauCa ??
                    "Số dư tiền mặt hoặc tiền cuối ca âm. Vui lòng đối soát trước khi đóng ca.");
            shift.TienCuoiCa = finance.TienCuoiCa;
            shift.ThoiGianDong = GetVietnamTime();
            shift.TrangThai = 0;
            db.Entry(shift).Property(c => c.TienCuoiCa).IsModified = true;
            db.Entry(shift).Property(c => c.ThoiGianDong).IsModified = true;
            db.Entry(shift).Property(c => c.TrangThai).IsModified = true;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { success = true, code = "CLOSE_SUCCESS", shift.MaCa, shift.TienCuoiCa, shift.ThoiGianDong });
        }
        catch (Exception ex) when (IsConcurrencyError(ex))
        {
            return Error(409, "SHIFT_CHANGED", "Ca vừa thay đổi. Vui lòng tải lại và kiểm tra.");
        }
    }
}
