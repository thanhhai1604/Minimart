using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MiniMart.Web.Controllers.Api;

public partial class POSShiftController
{
    public sealed record YeuCauSanPhamBanHang(string MaCa, string MaSP);

    // Chỉ lấy thông tin bán hàng, giá và thuế. Không đọc số lượng tồn khi quét.
    [HttpPost("san-pham-ban-hang")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SanPhamBanHang(
        [FromBody] YeuCauSanPhamBanHang yeuCau, CancellationToken ct = default)
    {
        if (yeuCau == null || string.IsNullOrWhiteSpace(yeuCau.MaCa) ||
            string.IsNullOrWhiteSpace(yeuCau.MaSP) || yeuCau.MaSP.Length > 20)
            return BadRequest(new { success = false, message = "Thiếu hoặc sai mã ca, mã sản phẩm." });

        var context = await GetContext();
        if (context == null) return Unauthorized();
        var (nv, st, pos, rights) = context.Value;
        if (!rights.CanSell || !await db.CaBanHangs.AsNoTracking().AnyAsync(c =>
            c.MaCa == yeuCau.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv &&
            c.TrangThai == 1 && c.ThoiGianDong == null, ct))
            return StatusCode(403);

        // Lấy siêu thị từ phiên POS. Giá và trạng thái bán được cấu hình theo siêu thị.
        var sanPham = await (
            from p in db.SanPhams.AsNoTracking()
            where p.MaSP == yeuCau.MaSP
            join k in db.SanPhamTonKhos.Where(x => x.MaST == st)
                on p.MaSP equals k.MaSP into dsKho
            from k in dsKho.DefaultIfEmpty()
            join t in db.Thues on p.MaThue equals t.MaThue into dsThue
            from t in dsThue.DefaultIfEmpty()
            select new
            {
                maSP = p.MaSP, upc = p.UPC, tenSP = p.TenSP, donViTinh = p.DonViTinh,
                giaGoc = (decimal?)k.GiaGoc, giaBan = (decimal?)k.GiaBan,
                trangThaiKinhDoanh = (int?)k.TrangThaiKinhDoanh,
                maThue = p.MaThue, thueSuat = (decimal?)t.ThueSuat
            }).SingleOrDefaultAsync(ct);

        return Ok(new { success = true, maST = st, maCa = yeuCau.MaCa, sanPham });
    }
}
