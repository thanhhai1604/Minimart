using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MiniMart.Web.Controllers.Api;

public partial class POSShiftController
{
    // Phân quyền theo ca nhận hàng trả. Hóa đơn gốc cũng phải thuộc cùng siêu thị.
    [HttpGet("phieu-tra-hang"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DanhSachPhieuTra([FromQuery] string? tuKhoa = null,
        [FromQuery] DateOnly? tuNgay = null, [FromQuery] DateOnly? denNgay = null, [FromQuery] int trang = 1)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanReturn) return StatusCode(403);
        const int soDong = 15;
        if (trang < 1 || trang > int.MaxValue / soDong || tuNgay > denNgay || tuKhoa?.Length > 100)
            return BadRequest(new { message = "Kiểm tra lại ngày, từ khóa và số trang." });

        var query = from t in db.TraHangs.AsNoTracking()
                    join c in Scope(nv, st, pos, rights.CanManageShifts) on t.MaCa equals c.MaCa
                    join h in db.HoaDons.AsNoTracking() on t.MaHD equals h.MaHD
                    join g in db.CaBanHangs.AsNoTracking() on h.MaCa equals g.MaCa
                    where g.MaST == st
                    select new { t.MaTH, t.MaHD, t.NgayTra, t.MaCa, t.MaNV, c.MaPOS, t.TongTienTra, t.LyDoTra };
        var key = tuKhoa?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(key))
            query = query.Where(t => t.MaTH.ToUpper().Contains(key) || t.MaHD.ToUpper().Contains(key));
        if (tuNgay is DateOnly start)
        {
            var from = start.ToDateTime(TimeOnly.MinValue);
            query = query.Where(t => t.NgayTra >= from);
        }
        if (denNgay is DateOnly end && end < DateOnly.MaxValue)
        {
            var until = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(t => t.NgayTra < until);
        }
        var tong = await query.CountAsync();
        trang = Math.Min(trang, Math.Max(1, (int)Math.Ceiling(tong / (double)soDong)));
        var phieu = await query.OrderByDescending(t => t.NgayTra).ThenByDescending(t => t.MaTH)
            .Skip((trang - 1) * soDong).Take(soDong).ToListAsync();
        return Ok(new { phieu, tong, trang, soDong, toanSieuThi = rights.CanManageShifts });
    }

    [HttpGet("phieu-tra-hang/{maTH}"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ChiTietPhieuTra(string maTH)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanReturn) return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var lienKet = await (from t in db.TraHangs.AsNoTracking()
            join c in Scope(nv, st, pos, rights.CanManageShifts) on t.MaCa equals c.MaCa
            join h in db.HoaDons.AsNoTracking() on t.MaHD equals h.MaHD
            join g in db.CaBanHangs.AsNoTracking() on h.MaCa equals g.MaCa
            where t.MaTH == maTH && g.MaST == st
            select new { t.MaHD, CaGoc = g, c.MaPOS, MaNV = t.MaNV ?? c.MaNV }).SingleOrDefaultAsync();
        if (lienKet == null) return NotFound(new { message = "Không tìm thấy phiếu trả hàng trong phạm vi được xem." });
        if (!await CheckoutReady()) return CheckoutNotReady();
        var don = await OrderSnapshot(lienKet.CaGoc, lienKet.MaHD, false, maTH);
        if (don is not JsonResult result) return don;
        var ten = await db.NhanViens.AsNoTracking().Where(n => n.MaNV == lienKet.MaNV)
            .Select(n => n.HoTen).FirstOrDefaultAsync();
        await tx.CommitAsync();
        return new JsonResult(new {
            maTH, maST = st, maPOS = lienKet.MaPOS, maNV = lienKet.MaNV,
            hoTen = ten ?? lienKet.MaNV, donGoc = result.Value
        }, new JsonSerializerOptions { PropertyNamingPolicy = null });
    }
}
