using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Models;

namespace MiniMart.Web.Controllers.Api;

public partial class POSShiftController
{
    public sealed class OrderPoints
    {
        public string MaHD { get; set; } = "";
        public int DiemCong { get; set; }
        public int DiemTru { get; set; }
        public decimal DaTra { get; set; }
    }

    private sealed class ChungTuPOS
    {
        public string MaHD { get; set; } = "";
        public string DuLieuDonHang { get; set; } = "";
    }

    private async Task<Dictionary<(string, string), SanPhamLucBan>> LaySanPhamLucBan(string ca, string[] ids)
    {
        var ketQua = new Dictionary<(string, string), SanPhamLucBan>();
        if (ids.Length == 0) return ketQua;
        var chungTu = await db.Database.SqlQuery<ChungTuPOS>($"""
            SELECT "MaHD", "DuLieuDonHang" FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaCa" = {ca} AND "MaHD" = ANY({ids})
            """).ToListAsync();
        foreach (var ct in chungTu)
        {
            try
            {
                using var doc = JsonDocument.Parse(ct.DuLieuDonHang);
                if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                    !doc.RootElement.TryGetProperty("SanPhamLucBan", out var ds) ||
                    ds.ValueKind != JsonValueKind.Array) continue;
                foreach (var sp in ds.Deserialize<SanPhamLucBan[]>() ?? [])
                    if (sp != null && !string.IsNullOrEmpty(sp.MaSP)) ketQua[(ct.MaHD, sp.MaSP)] = sp;
            }
            catch (JsonException)
            {
                // Chứng từ cũ có thể thiếu dữ liệu hiển thị. Đơn giá thực thu vẫn lấy từ hóa đơn.
                continue;
            }
        }
        return ketQua;
    }

    // Giữ nguyên tên các trường trong các object store của POSDongBoService.
    private async Task<IActionResult> OrderSnapshot(CaBanHang shift, string? id, bool canReturn, string? maPhieuTra = null)
    {
        var ca = shift.MaCa;
        var invoices = await db.HoaDons.AsNoTracking()
            .Where(h => h.MaCa == ca && (id == null || h.MaHD == id))
            .OrderByDescending(h => h.NgayLap).ThenByDescending(h => h.MaHD)
            .Select(h => new {
                h.MaHD, h.MaKH, h.MaCa, h.NgayLap, h.NgayHoanThanh,
                h.TongTienTruocThue, h.TongTienThue, TongTienDonHang = h.TongTien,
                h.TongTienThanhToan, h.TienThua, h.DiaChiGiaoHang, h.GhiChu, h.TrangThai
            }).ToListAsync();
        if (id != null && invoices.Count != 1)
            return Conflict(new { message = "Không tìm thấy hóa đơn đã ghi nhận. Cần đối soát với BO." });
        var ids = invoices.Select(h => h.MaHD).ToArray();
        var members = invoices.Select(h => h.MaKH).Distinct().ToArray();
        var rewards = await db.Database.SqlQuery<OrderPoints>($"""
            SELECT "MaHD", "DiemCong", "DiemTru", "TongTienTra" AS "DaTra"
            FROM public."POS_DIEMHOADON" WHERE "MaHD" = ANY({ids})
            """).ToListAsync();
        var lines = await db.ChiTietHoaDons.AsNoTracking().Where(l => ids.Contains(l.MaHD))
            .Select(l => new {
                l.MaHD, l.MaSP, SoLuongMua = l.SoLuong, DonGiaBan = l.DonGia,
                l.ThueSuat, l.TienThue, l.ThanhTien, l.TrangThai
            }).ToListAsync();
        var products = lines.Select(l => l.MaSP).Distinct().ToArray();
        var lucBan = await LaySanPhamLucBan(ca, ids);
        var kho = await db.SanPhamTonKhos.AsNoTracking()
            .Where(s => s.MaST == shift.MaST && products.Contains(s.MaSP))
            .Select(s => new { s.MaST, s.MaSP, s.GiaBan, s.GiaGoc, s.SoLuongTon, s.TrangThaiKinhDoanh })
            .ToDictionaryAsync(s => s.MaSP);
        var maCu = lines.Where(l => !lucBan.ContainsKey((l.MaHD, l.MaSP))).Select(l => l.MaSP).Distinct().ToArray();
        var danhMuc = await db.SanPhams.AsNoTracking().Where(p => maCu.Contains(p.MaSP))
            .Select(p => new { p.MaSP, p.TenSP, p.UPC }).ToDictionaryAsync(p => p.MaSP);
        // Khi xem một phiếu, chỉ trả dữ liệu của lần trả được phép xem.
        var returns = await db.TraHangs.AsNoTracking()
            .Where(t => ids.Contains(t.MaHD) && (maPhieuTra == null || t.MaTH == maPhieuTra))
            .Select(t => new {
                t.MaTH, t.MaHD, t.MaCa, t.MaNV, t.NgayTra, t.TongTienTruocThue,
                t.TongTienThue, t.TongTienTra, t.LoaiTraHang, t.LyDoTra
            }).ToListAsync();
        var returnIds = returns.Select(t => t.MaTH).ToArray();
        var data = new {
            state = "done", id, canReturn, rewards,
            CABANHANG = new[] { new {
                shift.MaCa, shift.MaST, shift.MaPOS, shift.MaNV, shift.ThoiGianMo,
                shift.ThoiGianDong, shift.TienCuoiCa, shift.TongTienBan, shift.TrangThai
            } },
            HOADON = invoices,
            CHITIETHOADON = lines.Select(l => {
                var sp = lucBan.GetValueOrDefault((l.MaHD, l.MaSP));
                var cu = danhMuc.GetValueOrDefault(l.MaSP);
                var gia = kho.GetValueOrDefault(l.MaSP);
                // Đơn cũ chỉ tham chiếu giá gốc BO khi giá bán còn trùng với hóa đơn.
                var thamChieu = sp == null && gia != null && gia.GiaBan == l.DonGiaBan && gia.GiaGoc > l.DonGiaBan;
                return new {
                    l.MaHD, l.MaSP, l.SoLuongMua, l.DonGiaBan, l.ThueSuat, l.TienThue, l.ThanhTien, l.TrangThai,
                    UPC = sp?.UPC ?? cu?.UPC, TenSP = sp?.TenSP ?? cu?.TenSP,
                    GiaGoc = sp?.GiaGoc ?? (thamChieu ? gia!.GiaGoc : l.DonGiaBan), GiaGocThamChieu = thamChieu
                };
            }).ToArray(),
            CHITIETTHANHTOAN = await db.ChiTietThanhToans.AsNoTracking()
                .Where(p => ids.Contains(p.MaHD))
                .Select(p => new { p.MaHD, p.MaPTTT, p.SoTienThanhToan }).ToListAsync(),
            KHACHHANG = await db.KhachHangs.AsNoTracking().Where(k => members.Contains(k.MaKH))
                .Select(k => new { k.MaKH, k.TenKH, k.DiemTichLuy, k.DiemSuDung, k.DiemKhaDung }).ToListAsync(),
            SANPHAMTONKHO = kho.Values.ToArray(),
            TRAHANG = returns,
            CHITIETTRAHANG = await db.ChiTietTraHangs.AsNoTracking().Where(l => returnIds.Contains(l.MaTH))
                .Select(l => new {
                    l.MaTH, l.MaSP, l.SoLuongTra, l.DonGiaTra, l.ThueSuat, l.TienThue,
                    l.ThanhTienTra, l.GhiChu
                }).ToListAsync()
        };
        return new JsonResult(data, new JsonSerializerOptions { PropertyNamingPolicy = null });
    }

    [HttpGet("orders"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Orders([FromQuery] string maCa)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var shift = await Scope(nv, st, pos, false)
            .SingleOrDefaultAsync(s => s.MaCa == maCa && s.TrangThai == 1 && s.ThoiGianDong == null);
        if (shift == null) return StatusCode(403);
        if (!await CheckoutReady()) return CheckoutNotReady();
        var response = await OrderSnapshot(shift, null, rights.CanReturn);
        await tx.CommitAsync();
        return response;
    }

    [HttpGet("customer-points"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CustomerPoints(string maCa, string maKH)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell || !await Scope(nv, st, pos, false).AnyAsync(s =>
            s.MaCa == maCa && s.TrangThai == 1 && s.ThoiGianDong == null)) return StatusCode(403);
        var member = await db.KhachHangs.AsNoTracking().Where(k => k.MaKH == maKH && k.MaKH != WalkIn)
            .Select(k => new { k.MaKH, k.DiemKhaDung }).SingleOrDefaultAsync();
        if (member == null) return NotFound();
        return Ok(new { id = member.MaKH, points = member.DiemKhaDung });
    }

    private Task<bool> HasOrderBook(string id) => db.Database.SqlQuery<bool>(
        $"""SELECT EXISTS(SELECT 1 FROM public."POS_DIEMHOADON" WHERE "MaHD"={id}) AS "Value" """).SingleAsync();

    // Chỉ cho hủy đơn hoàn thành chưa trả hàng trong ca đang mở của thu ngân.
    // Đơn COD chờ thu được xử lý ở BO với quyền WEB_BH_DH_HUY.
    [HttpPost("orders/cancel"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelSale([FromBody] CancelSoldOrderRequest r)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var shift = await LockShift(r.MaCa, nv, st, pos, false);
        if (shift == null || shift.TrangThai != 1 || shift.ThoiGianDong != null)
            return RejectSale("Ca không còn hoạt động.");
        if (!await CheckoutReady()) return CheckoutNotReady();
        var (approver, code, message) = await AuthorizeEmployee(r.XacNhan, st, "POS_BH_HUYDONDABAN");
        if (approver == null) return Error(403, code, message);
        if (approver.MaNV == nv) return Error(403, "SELF_APPROVAL", "Cần nhân viên khác xác nhận.");
        var bill = await db.HoaDons.SingleOrDefaultAsync(b => b.MaCa == r.MaCa && b.MaHD == r.MaHD);
        if (bill == null || bill.TrangThai != 1 || !await HasOrderBook(r.MaHD) ||
            await db.TraHangs.AnyAsync(t => t.MaHD == r.MaHD))
            return RejectSale("Chỉ hủy được đơn đã hoàn thành và chưa trả hàng.");
        var lines = await db.ChiTietHoaDons.AsNoTracking().Where(l => l.MaHD == r.MaHD).ToListAsync();
        var ids = lines.Select(l => l.MaSP).ToArray();
        var stock = await db.SanPhamTonKhos.Where(s => s.MaST == st && ids.Contains(s.MaSP))
            .ToDictionaryAsync(s => s.MaSP);
        if (lines.Count == 0 || lines.Any(l => l.SoLuong <= 0 || !stock.ContainsKey(l.MaSP)) ||
            !bill.TongTien.HasValue || shift.TongTienBan < bill.TongTien.Value)
            return RejectSale("Không khớp số liệu kho hoặc doanh số ca.");
        foreach (var line in lines)
            stock[line.MaSP].SoLuongTon = checked(stock[line.MaSP].SoLuongTon + line.SoLuong);
        shift.TongTienBan -= bill.TongTien.Value;
        bill.TrangThai = 4;
        bill.TongTienThanhToan = 0;
        bill.TienThua = 0;
        bill.NgayHoanThanh = null;
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE public."POS_DIEMHOADON" SET "MaNVHuy"={approver.MaNV}, "ThoiGianHuy"=now() WHERE "MaHD"={r.MaHD}""");
        var response = await OrderSnapshot(shift, r.MaHD, rights.CanReturn);
        await tx.CommitAsync();
        return response;
    }

    public sealed record ReturnItem(string MaSP, int SoLuong);
    public sealed record ReturnOrder(string MaTH, string MaCa, string MaHD, string LyDo, ReturnItem[] Items);

    [HttpPost("orders/return"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnSale([FromBody] ReturnOrder r)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanReturn) return StatusCode(403);
        if (!Regex.IsMatch(r.MaTH, @"\ATH[A-F0-9]{18}\z") || string.IsNullOrWhiteSpace(r.LyDo) ||
            r.Items.Length == 0 || r.Items.Any(l => l == null || string.IsNullOrWhiteSpace(l.MaSP) || l.SoLuong <= 0)
            || r.Items.Select(i => i.MaSP).Distinct().Count() != r.Items.Length)
            return RejectSale("Chọn sản phẩm, số lượng và nhập lý do trả hàng.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var shift = await LockShift(r.MaCa, nv, st, pos, false);
        if (shift == null || shift.TrangThai != 1 || shift.ThoiGianDong != null) return StatusCode(403);
        if (!await CheckoutReady()) return CheckoutNotReady();
        var bill = await db.HoaDons.SingleOrDefaultAsync(b => b.MaCa == r.MaCa && b.MaHD == r.MaHD);
        if (bill == null || !await HasOrderBook(r.MaHD)) return RejectSale("Không tìm thấy đơn đủ điều kiện.");
        var prior = await db.TraHangs.AsNoTracking().SingleOrDefaultAsync(t => t.MaTH == r.MaTH);
        if (prior != null)
        {
            var old = await db.ChiTietTraHangs.AsNoTracking().Where(l => l.MaTH == r.MaTH)
                .ToDictionaryAsync(l => l.MaSP, l => l.SoLuongTra);
            if (prior.MaHD != r.MaHD || prior.MaCa != r.MaCa || prior.MaNV != nv ||
                prior.LyDoTra != r.LyDo.Trim() || old.Count != r.Items.Length ||
                r.Items.Any(i => old.GetValueOrDefault(i.MaSP) != i.SoLuong))
                return RejectSale("Mã phiếu trả hàng đã được sử dụng.");
            return await OrderSnapshot(shift, r.MaHD, true);
        }
        if (bill.TrangThai is not (1 or 2)) return RejectSale("Không thể trả hàng với trạng thái hiện tại.");
        var lines = await db.ChiTietHoaDons.Where(l => l.MaHD == r.MaHD).ToDictionaryAsync(l => l.MaSP);
        var history = await db.ChiTietTraHangs.AsNoTracking()
            .Where(l => db.TraHangs.Any(t => t.MaHD == r.MaHD && t.MaTH == l.MaTH))
            .GroupBy(l => l.MaSP).Select(g => new { Id = g.Key, Qty = g.Sum(l => l.SoLuongTra) })
            .ToDictionaryAsync(x => x.Id, x => x.Qty);
        var ids = r.Items.Select(l => l.MaSP).ToArray();
        var stock = await db.SanPhamTonKhos.Where(s => s.MaST == st && ids.Contains(s.MaSP))
            .ToDictionaryAsync(s => s.MaSP);
        var details = new List<ChiTietTraHang>();
        foreach (var item in r.Items)
        {
            int prev = history.GetValueOrDefault(item.MaSP);
            if (!lines.TryGetValue(item.MaSP, out var line) || item.SoLuong > line.SoLuong - prev ||
                !stock.TryGetValue(item.MaSP, out var product))
                return RejectSale("Vượt số lượng còn được trả hoặc thiếu dữ liệu kho.");
            int after = prev + item.SoLuong;
            decimal Part(decimal value, int digits) =>
                decimal.Round(value * after / line.SoLuong, digits, MidpointRounding.AwayFromZero)
                - decimal.Round(value * prev / line.SoLuong, digits, MidpointRounding.AwayFromZero);
            details.Add(new ChiTietTraHang {
                MaTH = r.MaTH, MaSP = item.MaSP, SoLuongTra = item.SoLuong, DonGiaTra = line.DonGia,
                ThanhTienTra = Part(line.ThanhTien, 0), ThueSuat = line.ThueSuat, TienThue = Part(line.TienThue ?? 0, 2)
            });
            line.TrangThai = after == line.SoLuong ? 3 : 2;
            product.SoLuongTon = checked(product.SoLuongTon + item.SoLuong);
        }
        bool all = lines.Values.All(l => l.TrangThai == 3);
        decimal total = details.Sum(d => d.ThanhTienTra), tax = details.Sum(d => d.TienThue ?? 0m);
        db.TraHangs.Add(new TraHang {
            MaTH = r.MaTH, MaHD = bill.MaHD, MaCa = shift.MaCa, MaNV = nv,
            NgayTra = GetVietnamTime(), LyDoTra = r.LyDo.Trim(), LoaiTraHang = all ? 2 : 0,
            TongTienTra = total, TongTienThue = tax, TongTienTruocThue = total - tax, ChiTiets = details
        });
        // Tiền trả được trừ riêng theo TRAHANG khi đối soát ca.
        bill.TrangThai = all ? 3 : 2;
        await db.SaveChangesAsync();
        var response = await OrderSnapshot(shift, r.MaHD, true);
        await tx.CommitAsync();
        return response;
    }
}
