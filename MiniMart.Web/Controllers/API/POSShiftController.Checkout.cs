using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniMart.Web.Models;
using MiniMart.Web.Services.MoMo;
using Npgsql;

namespace MiniMart.Web.Controllers.Api;

public partial class POSShiftController
{
    private const string WalkIn = "KHVLMINIMART";

    // Mã hóa đơn hợp lệ: HD + 18 ký tự hex in hoa. Regex được sinh lúc biên dịch.
    [GeneratedRegex(@"\AHD[A-F0-9]{18}\z")]
    private static partial Regex MaHoaDonRegex();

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

    private ObjectResult CheckoutNotReady() => StatusCode(503, new
    {
        success = false,
        code = "CHECKOUT_SCHEMA_MISSING",
        message = "BO chưa có đủ bảng hoặc trigger thanh toán. Chạy toàn bộ ThanhToanPOS.sql v13.2 trên đúng database của MiniMart.Web."
    });

    private Task<bool> OpenWallet(string ca) => db.Database.SqlQuery<bool>(
        $"""SELECT EXISTS(SELECT 1 FROM public."POS_DOISOATTHANHTOAN" WHERE "MaCa"={ca} AND "TrangThai" IN ('DANG_CHO','DA_THU_TIEN')) AS "Value" """).SingleAsync();

    private Task<Receipt?> ReadSale(string id, string ca) => db.Database.SqlQuery<Receipt>(
        $"""SELECT "DuLieuDonHang","TrangThai" FROM public."POS_DOISOATTHANHTOAN" WHERE "MaHD"={id} AND "MaCa"={ca} """).SingleOrDefaultAsync();

    private BadRequestObjectResult RejectSale(string message) =>
        BadRequest(new { success = false, rejected = true, message });

    public sealed record GioHangPOS(string MaCa, SaleLine[] Items);
    private sealed record SanPhamLucBan(string MaSP, string UPC, string TenSP, decimal GiaGoc);
    private sealed record DongDaKiemTra(string MaSP, decimal GiaBan, int SoLuong, decimal ThueSuat,
        decimal ThanhTien, decimal TienThue, SanPhamLucBan LucBan);
    private sealed record LoiMatHang(string MaSP, string MaLoi, string ThongBao,
        decimal GiaPOS, decimal? GiaBO, decimal CanBan);

    // Không giữ hàng khi xem trước. Khi ghi hóa đơn phải đọc lại trong giao dịch Serializable.
    private async Task<(List<DongDaKiemTra> Dong, BadRequestObjectResult? Loi)> KiemTraMatHang(
        string st, SaleLine[] items)
    {
        var dong = new List<DongDaKiemTra>();
        if (items is not { Length: > 0 } || items.Any(i => i == null || string.IsNullOrWhiteSpace(i.Id)))
            return (dong, RejectSale("Đơn trống hoặc thiếu mã sản phẩm."));
        var sai = items.FirstOrDefault(i => i.Qty <= 0 || i.Qty > 9999 || decimal.Truncate(i.Qty) != i.Qty);
        if (sai != null)
            return (dong, RejectSale($"Sản phẩm {sai.Id} cần số lượng nguyên từ 1 đến 9.999 theo cấu trúc kho hiện tại."));
        var ids = items.Select(i => i.Id).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            return (dong, RejectSale("Cấu trúc hóa đơn hiện tại chỉ cho phép mỗi mã sản phẩm một dòng."));

        // Lấy cả dòng ngừng kinh doanh để phân biệt với sản phẩm chưa được gán cho siêu thị.
        var bangGia = await db.SanPhamTonKhos.AsNoTracking()
            .Where(s => s.MaST == st && ids.Contains(s.MaSP))
            .Select(s => new { s.MaSP, s.GiaGoc, s.GiaBan, s.TrangThaiKinhDoanh })
            .ToDictionaryAsync(s => s.MaSP);
        var sp = await db.SanPhams.AsNoTracking().Where(p => ids.Contains(p.MaSP))
            .Select(p => new { p.MaSP, p.MaThue, p.UPC, p.TenSP }).ToDictionaryAsync(p => p.MaSP);
        var thue = await db.Thues.AsNoTracking().ToDictionaryAsync(t => t.MaThue, t => t.ThueSuat);
        var loi = new List<LoiMatHang>();
        static string Tien(decimal so) => so.ToString("#,##0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " ₫";
        foreach (var i in items)
        {
            bangGia.TryGetValue(i.Id, out var s);
            void BaoLoi(string ma, string lyDo) => loi.Add(new(i.Id, ma, $"{i.Id} · {st} — {lyDo}",
                i.Price, s?.GiaBan, i.Qty));
            if (!sp.TryGetValue(i.Id, out var p))
            {
                BaoLoi("THIEU_SAN_PHAM", "Không tìm thấy sản phẩm trên BO. Kiểm tra lại danh mục.");
                continue;
            }
            if (s == null)
            {
                BaoLoi("THIEU_KHO", "Sản phẩm chưa được thiết lập giá bán tại siêu thị này. Kiểm tra phân bổ hàng trên BO.");
                continue;
            }
            if (s.TrangThaiKinhDoanh != 1)
            {
                BaoLoi("NGUNG_BAN", "Sản phẩm đang ngừng kinh doanh tại siêu thị này.");
                continue;
            }
            int sl = (int)i.Qty;
            if (s.GiaBan <= 0)
            {
                BaoLoi("GIA_KHONG_HOP_LE", $"Giá BO là {Tien(s.GiaBan)}. Kiểm tra giá bán trên BO.");
                continue;
            }
            if (s.GiaBan != i.Price)
                BaoLoi("LECH_GIA", $"Đơn giá POS {Tien(i.Price)}, đơn giá BO {Tien(s.GiaBan)}.");
            decimal rate = 0;
            if (p.MaThue != null && !thue.TryGetValue(p.MaThue, out rate))
            {
                BaoLoi("THIEU_THUE", "Thiếu thông tin thuế trên BO.");
                continue;
            }
            decimal pct = rate is > 0 and < 1 ? rate * 100 : rate;
            if (pct is < 0 or > 100)
            {
                BaoLoi("SAI_THUE", "Thuế suất không hợp lệ.");
                continue;
            }
            // Luôn tính từ giá do BO cấp. Không dùng giá POS để ghi hóa đơn.
            decimal sum = decimal.Round(s.GiaBan * sl, 0, MidpointRounding.AwayFromZero);
            dong.Add(new(s.MaSP, s.GiaBan, sl, rate, sum, decimal.Round(sum * pct / (100 + pct), 2),
                new SanPhamLucBan(s.MaSP, p.UPC, p.TenSP, s.GiaGoc)));
        }
        if (loi.Count == 0) return (dong, null);
        var daKiemTra = dong.ToDictionary(d => d.MaSP);
        bool chiLechGia = loi.All(l => l.MaLoi == "LECH_GIA");
        return (dong, BadRequest(new
        {
            success = false,
            rejected = true,
            code = "KIEM_TRA_GIO_HANG",
            maST = st,
            message = string.Join(" ", loi.Select(l => l.ThongBao)),
            chiTiet = loi.Select(l => new {
                maSP = l.MaSP,
                maLoi = l.MaLoi,
                thongBao = l.ThongBao,
                giaPOS = l.GiaPOS,
                giaBO = l.GiaBO,
                canBan = l.CanBan,
                giaGoc = bangGia.GetValueOrDefault(l.MaSP)?.GiaGoc,
                upc = sp.GetValueOrDefault(l.MaSP)?.UPC,
                tenSP = sp.GetValueOrDefault(l.MaSP)?.TenSP,
                thueSuat = daKiemTra.GetValueOrDefault(l.MaSP)?.ThueSuat
            }),
            tongTienBO = chiLechGia ? dong.Sum(d => d.ThanhTien) : (decimal?)null
        }));
    }

    [HttpPost("kiem-tra-gio-hang"), ValidateAntiForgeryToken]
    public async Task<IActionResult> KiemTraGioHang(
        [FromBody] GioHangPOS r,
        [FromServices] IMoMoPaymentService momoService,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (r == null || string.IsNullOrWhiteSpace(r.MaCa))
            return RejectSale("Dữ liệu giỏ hàng không hợp lệ.");
        if (!rights.CanSell || !await db.CaBanHangs.AsNoTracking().AnyAsync(c =>
            c.MaCa == r.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv &&
            c.TrangThai == 1 && c.ThoiGianDong == null, ct))
            return StatusCode(403);
        if (!await CheckoutReady()) return CheckoutNotReady();
        await TryReconcileExpiredMoMoAsync(r.MaCa, momoService, logger, ct);
        if (await OpenWallet(r.MaCa)) return await RejectOpenWalletAsync(r.MaCa, st, ct);
        var (dong, loi) = await KiemTraMatHang(st, r.Items);
        if (loi != null) return loi;
        return Ok(new { success = true, maST = st, maCa = r.MaCa, tongTienBO = dong.Sum(d => d.ThanhTien) });
    }

    [HttpPost("checkout/{mode}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(string mode, [FromBody] SaleRequest r)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);
        if (mode is not ("finish" or "status") || !MaHoaDonRegex().IsMatch(r.Id) ||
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
        string TaoDuLieu(PaymentPart[]? cacLan) => JsonSerializer.Serialize(new
        {
            MaKH = customerId,
            GhiChu = r.Note,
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
                var v131 = JsonSerializer.Serialize(new
                {
                    MaKH = customerId,
                    r.Note,
                    Items = items,
                    Payments = payments,
                    r.PaymentLines
                });
                var daLuu = existing.DuLieuDonHang;
                // Chỉ so sánh nội dung yêu cầu. Dữ liệu hiển thị và thông tin phiên MoMo do BO ghi thêm lúc bán.
                try
                {
                    if (JsonNode.Parse(daLuu) is JsonObject obj)
                    {
                        var removed = obj.Remove("SanPhamLucBan");
                        removed |= obj.Remove("MoMoInfo");
                        if (removed)
                            daLuu = obj.ToJsonString();
                    }
                }
                catch (JsonException)
                {
                    return Conflict(new { message = "Không đọc được dữ liệu đối soát của đơn. Không thu lại tiền." });
                }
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
            if (await OpenWallet(r.MaCa)) return await RejectOpenWalletAsync(r.MaCa, st, HttpContext.RequestAborted);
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
            var (dong, loi) = await KiemTraMatHang(st, r.Items);
            if (loi != null) return loi;
            var lines = dong.Select(d => new ChiTietHoaDon
            {
                MaHD = r.Id,
                MaSP = d.MaSP,
                SoLuong = d.SoLuong,
                DonGia = d.GiaBan,
                ThueSuat = d.ThueSuat,
                TienThue = d.TienThue,
                ThanhTien = d.ThanhTien,
                TrangThai = cod ? 0 : 1
            }).ToList();
            decimal total = lines.Sum(l => l.ThanhTien);
            decimal tax = lines.Sum(l => l.TienThue ?? 0m);
            decimal paid = amounts.Values.Sum(v => (decimal)v);
            decimal change = paid - total;
            if (total <= 0 || change < 0 || change > amounts.GetValueOrDefault("TIENMAT"))
                return RejectSale("Đơn chưa đủ tiền hoặc có khoản ngoài tiền mặt vượt giá trị đơn.");

            // Lưu cùng giao dịch để khi đổi bảng giá, xem đơn và trả hàng vẫn dùng giá lúc bán.
            var chungTu = JsonNode.Parse(duLieuDonHang)!.AsObject();
            chungTu["SanPhamLucBan"] = JsonSerializer.SerializeToNode(dong.Select(d => d.LucBan));
            duLieuDonHang = chungTu.ToJsonString();
            var now = GetVietnamTime();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO public."POS_DOISOATTHANHTOAN" ("MaHD","MaCa","DuLieuDonHang","TienMoMo","TrangThai")
                VALUES ({r.Id},{r.MaCa},{duLieuDonHang},0,'HOAN_TAT')
                """);
            db.HoaDons.Add(new HoaDon
            {
                MaHD = r.Id,
                MaCa = r.MaCa,
                MaKH = customerId,
                GhiChu = r.Note,
                NgayLap = now,
                TrangThai = cod ? 0 : 1,
                NgayHoanThanh = cod ? null : now,
                TongTien = total,
                TongTienThue = tax,
                TongTienTruocThue = total - tax,
                TongTienThanhToan = cod ? 0 : paid,
                TienThua = cod ? 0 : change
            });
            if (!cod) shift.TongTienBan += total;
            await db.SaveChangesAsync();
            db.ChiTietHoaDons.AddRange(lines);
            foreach (var payment in amounts)
                db.ChiTietThanhToans.Add(new ChiTietThanhToan
                {
                    MaHD = r.Id,
                    MaPTTT = payment.Key,
                    SoTienThanhToan = payment.Value
                });
            await db.SaveChangesAsync();

            // Trừ theo chi tiết đã ghi, kể cả đơn COD. Mỗi (MaHD, MaSP) chỉ có một dòng.
            // Không chặn tồn âm. Gửi lại cùng mã đã lưu sẽ trả kết quả ở nhánh ReadSale phía trên.
            var soDongDaTru = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE public."SANPHAMTONKHO" AS kho
                SET "SoLuongTon" = COALESCE(kho."SoLuongTon", 0) - ct."SoLuongMua"
                FROM public."CHITIETHOADON" AS ct
                WHERE ct."MaHD" = {r.Id} AND kho."MaST" = {st} AND kho."MaSP" = ct."MaSP"
                """);
            if (soDongDaTru != lines.Count)
                return RejectSale("Không cập nhật được đầy đủ sản phẩm tại siêu thị. Đơn chưa được ghi nhận.");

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
        catch (Exception ex) when (ex.GetBaseException() is PostgresException
        { SqlState: "23514", TableName: "SANPHAMTONKHO" })
        {
            return RejectSale("Ràng buộc dữ liệu kho trên BO đã chặn cập nhật. Đơn chưa được lưu. Vui lòng kiểm tra cấu hình kho.");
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