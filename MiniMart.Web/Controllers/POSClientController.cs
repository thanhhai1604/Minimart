using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.Models;
namespace MiniMart.Web.Controllers;

[Route("POSClient")]
public class POSClientController(MiniMartDbContext db) : Controller
{
    // 1. Hiển thị trang đăng nhập POS
    [HttpGet("Login")]
    public IActionResult Login() => View();
    // 2. Hiển thị màn hình chính POS
    [HttpGet("MainScreen")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult MainScreen()
    {
        return View();
    }
    // 3. Kiểm tra UUID của thiết bị
    private static bool Valid(Guid id) => id != Guid.Empty && id != Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
    // 4. Lấy thông tin cấu hình POS
    [HttpGet("GetConfiguration")]
    public async Task<IActionResult> GetConfiguration(Guid uuid)
    {
        if (!Valid(uuid))
            return BadRequest(new { message = "UUID thiết bị không hợp lệ." });
        var pos = await db.POS.AsNoTracking()
            .Where(p => p.UUID == uuid && p.TrangThai == 1)
            .Select(p => new
            {
                p.MaST,
                p.MaPOS,
                p.TenPOS,
                p.SieuThiNavigation!.TenST,
                Active = p.SieuThiNavigation!.TrangThai == 1
            })
            .SingleOrDefaultAsync();
        return Ok(new { configured = pos != null, pos });
    }
    // 5. Lấy danh sách siêu thị đang hoạt động
    [HttpGet("GetSieuThi")]
    public async Task<IActionResult> GetSieuThi()
    {
        return Ok(await db.SieuThis.AsNoTracking()
            .Where(s => s.TrangThai == 1)
            .OrderBy(s => s.MaST)
            .Select(s => new
            {
                s.MaST,
                s.TenST
            })
            .ToListAsync());
    }
    // 6. Lấy danh sách POS chưa được cấu hình
    [HttpGet("GetAvailablePOS")]
    public async Task<IActionResult> GetAvailablePOS(string maST)
    {
        return Ok(await db.POS.AsNoTracking()
            .Where(p => p.MaST == maST
                && p.TrangThai == 0
                && p.UUID == null
                && p.SieuThiNavigation!.TrangThai == 1)
            .OrderBy(p => p.MaPOS)
            .Select(p => new
            {
                p.MaPOS,
                p.TenPOS
            })
            .ToListAsync());
    }
    // 7. Dữ liệu yêu cầu cấu hình POS
    public sealed record ConfigurationRequest(
        Guid UUID,
        string MaST,
        string MaPOS,
        string TenDN,
        string MatKhau);
    // 8. Kiểm tra dữ liệu bắt buộc tại server, không phụ thuộc JavaScript
    private BadRequestObjectResult? ValidateRequest(ConfigurationRequest? r)
    {
        if (r == null || !Valid(r.UUID))
            return BadRequest(new { message = "Không thể xác định UUID của thiết bị POS!" });
        if (string.IsNullOrWhiteSpace(r.MaST))
            return BadRequest(new { message = "Vui lòng chọn siêu thị trực thuộc!" });
        if (string.IsNullOrWhiteSpace(r.MaPOS))
            return BadRequest(new { message = "Vui lòng chọn thiết bị POS!" });
        if (string.IsNullOrWhiteSpace(r.TenDN))
            return BadRequest(new { message = "Vui lòng nhập tên đăng nhập!" });
        if (string.IsNullOrWhiteSpace(r.MatKhau))
            return BadRequest(new { message = "Vui lòng nhập mật khẩu!" });
        return null;
    }
    // 9. Xác thực tài khoản, quyền cha, quyền thao tác và phạm vi siêu thị
    private async Task<IActionResult?> CheckPermission(ConfigurationRequest r, bool releasing)
    {
        var nv = await db.NhanViens.AsNoTracking()
            .FirstOrDefaultAsync(n => n.TenDN == r.TenDN.Trim());
        if (nv == null || string.IsNullOrEmpty(nv.MatKhau) ||
            new PasswordHasher<NhanVien>().VerifyHashedPassword(
                nv, nv.MatKhau, r.MatKhau) == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new
            {
                message = "Tên đăng nhập hoặc mật khẩu không chính xác!"
            });
        }
        if (nv.TrangThai != 1)
        {
            return StatusCode(403, new
            {
                message = "Tài khoản đã bị vô hiệu hóa!"
            });
        }
        var permissions = await db.Database.SqlQueryRaw<string>(
            "SELECT \"MaPQ\" AS \"Value\" FROM \"VAITRO_PHANQUYEN\" WHERE \"MaVaiTro\" = {0}",
            nv.MaVaiTro ?? string.Empty)
            .ToListAsync();
        // Kiểm tra quyền cha cấu hình POS
        if (!permissions.Contains("POS_CAUHINH"))
        {
            return StatusCode(403, new
            {
                message = "Bạn không có quyền truy cập chức năng cấu hình POS!"
            });
        }
        // Kiểm tra quyền lưu cấu hình hoặc hủy liên kết POS
        var permission = releasing
            ? "POS_CH_HUYLIENKET"
            : "POS_CH_LUUPOS";
        if (!permissions.Contains(permission))
        {
            return StatusCode(403, new
            {
                message = releasing
                    ? "Bạn không có quyền hủy liên kết POS!"
                    : "Bạn không có quyền lưu cấu hình POS!"
            });
        }
        // Chỉ NULL mới có phạm vi toàn hệ thống
        if (nv.MaST != null && nv.MaST != r.MaST)
        {
            var tenST = await db.SieuThis.AsNoTracking()
                .Where(s => s.MaST == r.MaST)
                .Select(s => s.TenST)
                .FirstOrDefaultAsync();
            var action = releasing ? "hủy liên kết" : "cấu hình";
            return StatusCode(403, new
            {
                message = $"Bạn không có quyền {action} POS tại siêu thị: {r.MaST} - {tenST ?? r.MaST}!"
            });
        }
        return null;
    }
    // 10. Lưu cấu hình POS
    [HttpPost("SaveConfiguration"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveConfiguration([FromBody] ConfigurationRequest r)
    {
        if (ValidateRequest(r) is { } invalid)
            return invalid;
        if (await CheckPermission(r, false) is { } denied)
            return denied;
        if (await db.POS.AnyAsync(p => p.UUID == r.UUID))
        {
            return Conflict(new
            {
                message = "Thiết bị đã được cấu hình. Hãy hủy liên kết POS trước."
            });
        }
        try
        {
            var count = await db.POS
                .Where(p => p.MaST == r.MaST
                    && p.MaPOS == r.MaPOS
                    && p.TrangThai == 0
                    && p.UUID == null
                    && p.SieuThiNavigation!.TrangThai == 1)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.UUID, (Guid?)r.UUID)
                    .SetProperty(p => p.TrangThai, 1));
            return count == 1
                ? Ok(new { message = "Lưu cấu hình POS thành công!" })
                : Conflict(new { message = "POS này không còn khả dụng. Vui lòng chọn POS khác!" });
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "23505")
        {
            return Conflict(new
            {
                message = "UUID đã được gán cho POS khác."
            });
        }
    }
    // 11. Hủy liên kết POS
    [HttpPost("ReleaseConfiguration"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ReleaseConfiguration([FromBody] ConfigurationRequest r)
    {
        if (ValidateRequest(r) is { } invalid)
            return invalid;
        if (await CheckPermission(r, true) is { } denied)
            return denied;
        var count = await db.POS
            .Where(p => p.UUID == r.UUID
                && p.MaST == r.MaST
                && p.MaPOS == r.MaPOS
                && p.TrangThai == 1)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.UUID, (Guid?)null)
                .SetProperty(p => p.TrangThai, 0));
        return count == 1
            ? Ok(new { message = "Hủy liên kết POS thành công!" })
            : Conflict(new { message = "POS này đã được hủy liên kết hoặc cấu hình đã thay đổi!" });
    }
}