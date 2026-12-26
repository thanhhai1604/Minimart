using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Models;
using Npgsql;

namespace MiniMart.Web.Controllers.Api;

public partial class POSShiftController
{
    private const string WalkIn = "KHVLMINIMART";
    public record SaleLine(string Id, decimal Qty, decimal Price);
    public record PaymentPart(string Id, long Amount);
    public record SaleRequest(string Id, string MaCa, string? MaKH, string? Note,
        SaleLine[] Items, Dictionary<string, long> Payments, PaymentPart[]? PaymentLines = null);
    public sealed class Receipt
    {
        public string DuLieuDonHang { get; set; } = "";
        public string TrangThai { get; set; } = "";
    }

    // Không chạy DDL hoặc thay đổi quyền DB từ yêu cầu của thu ngân.
    private Task<bool> CheckoutReady() => db.Database.SqlQueryRaw<bool>("""
        SELECT to_regclass('public."POS_DOISOATTHANHTOAN"') IS NOT NULL
           AND to_regclass('public."POS_DIEMHOADON"') IS NOT NULL
           AND to_regprocedure('public."POS_TinhLaiDiemHoaDon"(text)') IS NOT NULL
           AND (SELECT count(*) FROM pg_catalog.pg_trigger
                WHERE tgenabled IN ('A','O') AND (
                    (tgrelid=to_regclass('public."POS_DIEMHOADON"') AND tgname='TRG_POS_DIEMHOADON_THEM')
                    OR (tgrelid=to_regclass('public."HOADON"') AND tgname='TRG_POS_HOADON_CAPNHAT')
                    OR (tgrelid=to_regclass('public."TRAHANG"') AND tgname='TRG_POS_TRAHANG_CAPNHAT')
                )) = 3 AS "Value"
        """).SingleAsync();

    private ObjectResult CheckoutNotReady() => StatusCode(503, new {
        success = false, code = "CHECKOUT_SCHEMA_MISSING",
        message = "BO chưa có đủ bảng hoặc trigger thanh toán. Chạy toàn bộ ThanhToanPOS.sql v13.2 trên đúng database của MiniMart.Web."
    });

    private Task<bool> OpenWallet(string ca) => db.Database.SqlQuery<bool>(
        $"""SELECT EXISTS(SELECT 1 FROM public."POS_DOISOATTHANHTOAN" WHERE "MaCa"={ca} AND "TrangThai" IN ('DANG_CHO','DA_THU_TIEN')) AS "Value" """).SingleAsync();

    private Task<Receipt?> ReadSale(string id, string ca) => db.Database.SqlQuery<Receipt>(
        $"""SELECT "DuLieuDonHang","TrangThai" FROM public."POS_DOISOATTHANHTOAN" WHERE "MaHD"={id} AND "MaCa"={ca} """).SingleOrDefaultAsync();

    private BadRequestObjectResult RejectSale(string message) =>
        BadRequest(new { success = false, rejected = true, message });

    [HttpPost("checkout/{mode}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(string mode, [FromBody] SaleRequest r)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);
        if (mode is not ("finish" or "status") || !Regex.IsMatch(r.Id, @"\AHD[A-F0-9]{18}\z") ||
            string.IsNullOrWhiteSpace(r.MaCa) || r.Items.Any(i => i == null || string.IsNullOrWhiteSpace(i.Id)))
            return RejectSale("Mã hóa đơn, ca hoặc sản phẩm không hợp lệ.");

        string customerId = string.IsNullOrWhiteSpace(r.MaKH) ? WalkIn : r.MaKH.Trim();
        var amounts = r.Payments;
        var items = r.Items.OrderBy(x => x.Id, StringComparer.Ordinal);
        var payments = amounts.OrderBy(x => x.Key, StringComparer.Ordinal);
        if (r.PaymentLines is { } parts)
        {
            if (parts.Length == 0 || parts.Any(p => p == null || string.IsNullOrWhiteSpace(p.Id)
                || p.Amount is <= 0 or > 999999999999L || (p.Id == "DIEMTHUONG" && p.Amount % 20000 != 0)))
                return RejectSale("Có dòng thanh toán không hợp lệ.");
            var sums = parts.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.Sum(p => (decimal)p.Amount));
            if (sums.Count != amounts.Count || amounts.Any(p => !sums.TryGetValue(p.Key, out var n) || n != p.Value))
                return RejectSale("Các dòng thanh toán không khớp với tổng từng phương thức.");
        }
        // Tên trường tiếng Việt trong dữ liệu lưu tại BO. Giữ hợp đồng API với POS.
        string TaoDuLieu(PaymentPart[]? cacLan) => JsonSerializer.Serialize(new {
            MaKH = customerId, GhiChu = r.Note,
            SanPham = items.Select(i => new { MaSP = i.Id, SoLuong = i.Qty, DonGia = i.Price }),
            ThanhToan = payments.Select(p => new { MaPTTT = p.Key, SoTien = p.Value }),
            CacLanThanhToan = cacLan?.Select(p => new { MaPTTT = p.Id, SoTien = p.Amount })
        });
        var duLieuDonHang = TaoDuLieu(r.PaymentLines);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var shift = await LockShift(r.MaCa, nv, st, pos, false);
            if (shift == null) return StatusCode(403);
            if (!await CheckoutReady()) return CheckoutNotReady();
            var existing = await ReadSale(r.Id, r.MaCa);
            if (existing != null)
            {
                // Đọc cả chứng từ cũ, tránh thu lại tiền khi nâng cấp giữa phiên.
                var v12 = JsonSerializer.Serialize(new { r.MaKH, r.Note, r.Items });
                var v13 = JsonSerializer.Serialize(new { MaKH = customerId, r.Note, Items = items, Payments = payments });
                var v131 = JsonSerializer.Serialize(new {
                    MaKH = customerId, r.Note, Items = items, Payments = payments, r.PaymentLines
                });
                var daLuu = existing.DuLieuDonHang;
                if (existing.TrangThai != "HOAN_TAT" ||
                    (daLuu != duLieuDonHang && daLuu != TaoDuLieu(null) && daLuu != v131 && daLuu != v13 && daLuu != v12))
                    return Conflict(new { message = "Mã đơn đã có giao dịch khác. Cần đối soát." });
                var saved = await OrderSnapshot(shift, r.Id, rights.CanReturn);
                await tx.CommitAsync();
                return saved;
            }
            if (await db.HoaDons.AsNoTracking().AnyAsync(b => b.MaHD == r.Id))
                return Conflict(new { message = "Hóa đơn đã tồn tại nhưng thiếu dữ liệu đối soát. Không thu lại tiền." });
            if (mode == "status") return Ok(new { state = "missing", id = r.Id });
            if (shift.TrangThai != 1 || shift.ThoiGianDong != null)
                return RejectSale("Ca bán hàng đã đóng.");
            if (amounts.Count == 0 || amounts.Any(p => p.Value is <= 0 or > 999999999999L ||
                p.Key is not ("TIENMAT" or "COD" or "CHUYENKHOAN" or "DIEMTHUONG")))
                return RejectSale("Khoản thanh toán không hợp lệ hoặc chưa hỗ trợ.");
            if (r.Items.Length == 0 || r.Items.Any(i => i.Qty <= 0 || i.Qty > 9999 ||
                decimal.Truncate(i.Qty) != i.Qty) || r.Items.Select(i => i.Id).Distinct().Count() != r.Items.Length)
                return RejectSale("Kiểm tra số lượng. Cấu trúc kho hiện tại cần số nguyên và mỗi mã một dòng.");
            if (await OpenWallet(r.MaCa)) return RejectSale("Cần đối soát giao dịch MoMo cũ.");
            var methods = amounts.Keys.ToArray();
            if (await db.PTThanhToans.CountAsync(p => p.TrangThai == 1 && methods.Contains(p.MaPTTT)) != methods.Length)
                return RejectSale("Phương thức thanh toán đã ngừng hoạt động.");

            var customer = await db.KhachHangs.AsNoTracking().SingleOrDefaultAsync(k => k.MaKH == customerId);
            if (customer == null) return RejectSale("Không tìm thấy khách hàng.");
            long redeemed = amounts.GetValueOrDefault("DIEMTHUONG");
            if (redeemed % 20000 != 0 || (redeemed > 0 && (customerId == WalkIn ||
                redeemed / 200 > customer.DiemKhaDung || redeemed / 200 > (long)customer.DiemTichLuy - customer.DiemSuDung)))
                return RejectSale("Điểm không đủ hoặc không phải bội số của 100. Kiểm tra lại khách hàng.");

            var cod = amounts.ContainsKey("COD");
            var ids = r.Items.Select(x => x.Id).ToArray();
            var stock = await db.SanPhamTonKhos.Where(s => s.MaST == st && ids.Contains(s.MaSP)
                && s.TrangThaiKinhDoanh == 1).ToDictionaryAsync(s => s.MaSP);
            var products = await db.SanPhams.AsNoTracking().Where(p => ids.Contains(p.MaSP))
                .Select(p => new { p.MaSP, p.MaThue }).ToDictionaryAsync(p => p.MaSP);
            var taxes = await db.Thues.AsNoTracking().ToDictionaryAsync(t => t.MaThue, t => t.ThueSuat);
            var lines = new List<ChiTietHoaDon>();
            foreach (var i in r.Items)
            {
                if (!stock.TryGetValue(i.Id, out var s) || !products.TryGetValue(i.Id, out var p)
                    || s.SoLuongTon < i.Qty || s.GiaBan != i.Price || i.Price <= 0)
                    return RejectSale("Giá hoặc tồn kho đã thay đổi. Kiểm tra " + i.Id);
                decimal rate = 0;
                if (p.MaThue != null && !taxes.TryGetValue(p.MaThue, out rate))
                    return RejectSale("Thiếu thuế của " + i.Id);
                decimal pct = rate is > 0 and < 1 ? rate * 100 : rate;
                if (pct is < 0 or > 100) return RejectSale("Thuế suất không hợp lệ.");
                decimal sum = decimal.Round(i.Price * i.Qty, 0, MidpointRounding.AwayFromZero);
                lines.Add(new ChiTietHoaDon {
                    MaHD = r.Id, MaSP = i.Id, SoLuong = (int)i.Qty, DonGia = i.Price,
                    ThueSuat = rate, TienThue = decimal.Round(sum * pct / (100 + pct), 2),
                    ThanhTien = sum, TrangThai = cod ? 0 : 1
                });
                s.SoLuongTon -= (int)i.Qty;
            }
            decimal total = lines.Sum(l => l.ThanhTien);
            decimal tax = lines.Sum(l => l.TienThue ?? 0m);
            decimal paid = amounts.Values.Sum(v => (decimal)v);
            decimal change = paid - total;
            if (total <= 0 || change < 0 || change > amounts.GetValueOrDefault("TIENMAT"))
                return RejectSale("Đơn chưa đủ tiền hoặc có khoản ngoài tiền mặt vượt giá trị đơn.");

            var now = GetVietnamTime();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO public."POS_DOISOATTHANHTOAN" ("MaHD","MaCa","DuLieuDonHang","TienMoMo","TrangThai")
                VALUES ({r.Id},{r.MaCa},{duLieuDonHang},0,'HOAN_TAT')
                """);
            db.HoaDons.Add(new HoaDon {
                MaHD = r.Id, MaCa = r.MaCa, MaKH = customerId, GhiChu = r.Note, NgayLap = now,
                TrangThai = cod ? 0 : 1, NgayHoanThanh = cod ? null : now,
                TongTien = total, TongTienThue = tax, TongTienTruocThue = total - tax,
                TongTienThanhToan = cod ? 0 : paid, TienThua = cod ? 0 : change
            });
            if (!cod) shift.TongTienBan += total;
            await db.SaveChangesAsync();
            db.ChiTietHoaDons.AddRange(lines);
            foreach (var payment in amounts)
                db.ChiTietThanhToans.Add(new ChiTietThanhToan {
                    MaHD = r.Id, MaPTTT = payment.Key, SoTienThanhToan = payment.Value
                });
            await db.SaveChangesAsync();

            // Trigger dùng cùng giao dịch với hóa đơn, kho, chi tiết và ca bán hàng.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO public."POS_DIEMHOADON" ("MaHD","MaKH","TienDoiDiem")
                VALUES ({r.Id},{customerId},{redeemed})
                """);
            // Phát hiện trigger cũ cộng hoặc trừ điểm trùng ngay trong giao dịch.
            var updated = await db.KhachHangs.AsNoTracking().SingleAsync(x => x.MaKH == customerId);
            decimal earned = cod || customerId == WalkIn ? 0m : decimal.Floor((total - redeemed) / 10000m);
            if (updated.DiemTichLuy != customer.DiemTichLuy + earned ||
                updated.DiemSuDung != customer.DiemSuDung + redeemed / 200 ||
                updated.DiemKhaDung != Math.Max(0, updated.DiemTichLuy - updated.DiemSuDung))
                return RejectSale("Số dư điểm không khớp. BO đã hủy giao dịch. Kiểm tra dữ liệu và trigger điểm.");
            var response = await OrderSnapshot(shift, r.Id, rights.CanReturn);
            await tx.CommitAsync();
            return response;
        }
        catch (PostgresException ex) when (ex.MessageText == "POS_SODUDIEM_KHONGHOPLE")
        {
            return RejectSale("Số dư điểm đã thay đổi. Vui lòng kiểm tra lại khách hàng.");
        }
        catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "42P01" } pg &&
            (pg.MessageText.Contains("POS_DOISOATTHANHTOAN") || pg.MessageText.Contains("POS_DIEMHOADON")))
        {
            return CheckoutNotReady();
        }
        catch (Exception ex) when (ex.GetBaseException() is PostgresException
            { SqlState: "40001" or "40P01" or "23505" })
        {
            // Chỉ đối soát/gửi lại cùng mã, không tạo mã mới khi chưa biết kết quả.
            return Conflict(new { message = "Có giao dịch đồng thời. Hãy kiểm tra lại cùng mã đơn." });
        }
    }
}
