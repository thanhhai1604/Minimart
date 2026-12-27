using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniMart.Web.Models;
using MiniMart.Web.Services.MoMo;
using Npgsql;

namespace MiniMart.Web.Controllers.Api;

public partial class POSShiftController
{
    public sealed class MoMoSaleRow
    {
        public string MaHD { get; set; } = string.Empty;
        public string MaCa { get; set; } = string.Empty;
        public string DuLieuDonHang { get; set; } = string.Empty;
        public long TienMoMo { get; set; }
        public string? MaQR { get; set; }
        public long? MaGiaoDichMoMo { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public DateTimeOffset ThoiGianTao { get; set; }
    }

    private sealed record MoMoMeta(
        string RequestId,
        string? PayUrl,
        string? Deeplink,
        DateTimeOffset ExpiresAtUtc);

    public sealed record MoMoConfigUpdateRequest(
        bool Enabled,
        string PartnerCode,
        string AccessKey,
        string? SecretKey,
        string CreateEndpoint,
        string QueryEndpoint,
        string RedirectUrl,
        string IpnUrl,
        string RequestType,
        int TimeoutMinutes);

    public sealed record MoMoCancelRequest(string OrderId);

    public sealed record MoMoMockRequest(string OrderId, bool Success = true);

    private static string MaskSecret(string secret)
    {
        if (string.IsNullOrEmpty(secret)) return string.Empty;
        return secret.Length <= 4 ? new string('•', secret.Length) : $"••••••{secret[^4..]}";
    }

    private static MoMoMeta? ReadMoMoMeta(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("MoMoInfo", out var el))
                return null;
            return el.Deserialize<MoMoMeta>();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsHomePageMoMoUrl(string url)
    {
        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) &&
               (uri.Host.Equals("momo.vn", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.Equals("www.momo.vn", StringComparison.OrdinalIgnoreCase));
    }

    // Đọc các giao dịch MoMo đang treo của ca (chỉ đọc DB, an toàn khi gọi trong Transaction Serializable)
    private async Task<List<object>> ReadOpenMoMoItemsAsync(string maCa, CancellationToken ct = default)
    {
        var rows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaCa" = {maCa} AND "TrangThai" IN ('DANG_CHO','DA_THU_TIEN')
            ORDER BY "ThoiGianTao" DESC
            """).ToListAsync(ct);

        return [.. rows.Select(row =>
        {
            var meta = ReadMoMoMeta(row.DuLieuDonHang);
            return (object)new
            {
                id = row.MaHD,
                orderId = row.MaHD,
                status = row.TrangThai,
                amount = row.TienMoMo,
                transId = row.MaGiaoDichMoMo,
                qrData = row.MaQR,
                payUrl = meta?.PayUrl,
                deeplink = meta?.Deeplink,
                expiresAtUtc = meta?.ExpiresAtUtc ?? row.ThoiGianTao.AddMinutes(10),
                createdAtUtc = row.ThoiGianTao
            };
        })];
    }

    private async Task<BadRequestObjectResult> RejectOpenWalletAsync(
        string maCa,
        string maST,
        CancellationToken ct = default)
    {
        var items = await ReadOpenMoMoItemsAsync(maCa, ct);
        return BadRequest(new
        {
            success = false,
            rejected = true,
            code = "MOMO_PENDING",
            maST,
            message = "Cần đối soát giao dịch MoMo cũ.",
            momoPending = items
        });
    }

    // Tự tra soát các giao dịch DANG_CHO đã hết hạn (phải gọi NGOÀI DB transaction).
    // Chỉ tự chuyển trạng thái khi MoMo phản hồi rõ ràng (IsPaid hoặc IsFinalFailure); không tự đóng khi mất mạng hoặc đang chờ.
    private async Task TryReconcileExpiredMoMoAsync(
        string maCa,
        IMoMoPaymentService momoService,
        ILogger logger,
        CancellationToken ct = default)
    {
        var pendingRows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaCa" = {maCa} AND "TrangThai" = 'DANG_CHO'
            """).ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        foreach (var row in pendingRows)
        {
            var meta = ReadMoMoMeta(row.DuLieuDonHang);
            var expiresAt = meta?.ExpiresAtUtc ?? row.ThoiGianTao.AddMinutes(10);
            if (expiresAt > now) continue;

            var query = await momoService.QueryPaymentAsync(row.MaHD, meta?.RequestId ?? row.MaHD, ct);
            if (!query.QueryOk || (!query.IsPaid && !query.IsFinalFailure)) continue;

            try
            {
                await ProcessMoMoResultAsync(
                    row.MaHD, query.IsPaid, query.IsFinalFailure, query.Amount, query.TransId, logger, ct);
            }
            catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
            {
                logger.LogWarning(ex, "Xung đột transaction khi tự đối soát đơn MoMo quá hạn {OrderId}.", row.MaHD);
            }
        }
    }

    // ------------------------------------------------------
    // 1. CẤU HÌNH MOMO (Cấu hình POS > Cấu hình PTTT online > MoMo)
    // ------------------------------------------------------
    [HttpGet("momo/config")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMoMoConfig(
        [FromServices] IMoMoConfigService configService,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null)
            return StatusCode(401, new { success = false, code = "INVALID_SESSION", message = "Phiên POS không hợp lệ." });

        var (_, _, _, rights) = ctx.Value;
        if (!rights.CanViewPaymentSettings)
            return StatusCode(403, new { success = false, code = "NO_PERMISSION", message = "Bạn không có quyền xem cấu hình POS." });

        var cfg = await configService.GetActiveConfigAsync(ct);
        return Ok(new
        {
            success = true,
            canSave = rights.CanSavePaymentSettings,
            source = cfg.Source,
            enabled = cfg.Enabled,
            partnerCode = cfg.PartnerCode,
            accessKey = cfg.AccessKey,
            hasSecretKey = !string.IsNullOrWhiteSpace(cfg.SecretKey),
            secretKeyMask = MaskSecret(cfg.SecretKey),
            createEndpoint = cfg.CreateEndpoint,
            queryEndpoint = cfg.QueryEndpoint,
            redirectUrl = cfg.RedirectUrl,
            ipnUrl = cfg.IpnUrl,
            requestType = cfg.RequestType,
            timeoutMinutes = cfg.TimeoutMinutes,
            hasCredentials = cfg.HasCredentials,
            updatedAt = cfg.UpdatedAt,
            updatedBy = cfg.UpdatedBy
        });
    }

    [HttpPut("momo/config")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMoMoConfig(
        [FromBody] MoMoConfigUpdateRequest req,
        [FromServices] IMoMoConfigService configService,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null)
            return StatusCode(401, new { success = false, code = "INVALID_SESSION", message = "Phiên POS không hợp lệ." });

        var (nv, _, _, rights) = ctx.Value;
        if (!rights.CanSavePaymentSettings)
            return StatusCode(403, new { success = false, code = "NO_PERMISSION", message = "Bạn không có quyền lưu cấu hình thanh toán online." });

        if (req == null)
            return BadRequest(new { success = false, message = "Dữ liệu cấu hình không hợp lệ." });

        static bool IsBadUrl(string? u) =>
            !Uri.TryCreate(u?.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http");

        if (req.Enabled)
        {
            if (string.IsNullOrWhiteSpace(req.PartnerCode) || string.IsNullOrWhiteSpace(req.AccessKey))
                return BadRequest(new { success = false, message = "Vui lòng nhập đầy đủ PartnerCode và AccessKey." });

            var current = await configService.GetActiveConfigAsync(ct);
            if (string.IsNullOrWhiteSpace(req.SecretKey) && string.IsNullOrWhiteSpace(current.SecretKey))
                return BadRequest(new { success = false, message = "Vui lòng nhập SecretKey cho lần cấu hình đầu tiên." });

            if (IsBadUrl(req.CreateEndpoint) || IsBadUrl(req.QueryEndpoint) ||
                IsBadUrl(req.RedirectUrl) || IsBadUrl(req.IpnUrl))
                return BadRequest(new { success = false, message = "CreateEndpoint, QueryEndpoint, RedirectUrl và IpnUrl phải là URL http/https hợp lệ." });

            if (IsHomePageMoMoUrl(req.CreateEndpoint) || IsHomePageMoMoUrl(req.QueryEndpoint))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "https://momo.vn là trang chủ, không phải API endpoint. Dùng https://test-payment.momo.vn/v2/gateway/api/create và /query cho Sandbox."
                });
            }
        }

        if (req.TimeoutMinutes is < 2 or > 30)
            return BadRequest(new { success = false, message = "Thời gian chờ mã QR phải từ 2 đến 30 phút." });

        try
        {
            var saved = await configService.SaveConfigAsync(
                new SaveMoMoConfigInput(
                    req.Enabled,
                    req.PartnerCode ?? string.Empty,
                    req.AccessKey ?? string.Empty,
                    req.SecretKey,
                    req.CreateEndpoint ?? string.Empty,
                    req.QueryEndpoint ?? string.Empty,
                    req.RedirectUrl ?? string.Empty,
                    req.IpnUrl ?? string.Empty,
                    string.IsNullOrWhiteSpace(req.RequestType) ? "captureWallet" : req.RequestType,
                    req.TimeoutMinutes),
                nv,
                ct);

            return Ok(new
            {
                success = true,
                message = "Đã lưu cấu hình MoMo.",
                source = saved.Source,
                enabled = saved.Enabled,
                partnerCode = saved.PartnerCode,
                accessKey = saved.AccessKey,
                hasSecretKey = !string.IsNullOrWhiteSpace(saved.SecretKey),
                secretKeyMask = MaskSecret(saved.SecretKey),
                createEndpoint = saved.CreateEndpoint,
                queryEndpoint = saved.QueryEndpoint,
                redirectUrl = saved.RedirectUrl,
                ipnUrl = saved.IpnUrl,
                requestType = saved.RequestType,
                timeoutMinutes = saved.TimeoutMinutes,
                hasCredentials = saved.HasCredentials,
                updatedAt = saved.UpdatedAt,
                updatedBy = saved.UpdatedBy
            });
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            return StatusCode(503, new
            {
                success = false,
                message = "Chưa tạo bảng POS_CAUHINHMOMO trên PostgreSQL. Hãy chạy script SQL tạo bảng trước."
            });
        }
    }

    // ------------------------------------------------------
    // 2. DANH SÁCH GIAO DỊCH MOMO ĐANG TREO THEO CA
    // ------------------------------------------------------
    [HttpGet("momo/pending")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMoMoPending(
        [FromQuery] string maCa,
        [FromServices] IMoMoPaymentService momoService,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);
        if (string.IsNullOrWhiteSpace(maCa))
            return BadRequest(new { success = false, message = "Thiếu mã ca." });

        var shift = await db.CaBanHangs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.MaCa == maCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv, ct);
        if (shift == null) return StatusCode(403);

        if (!await CheckoutReady()) return CheckoutNotReady();

        await TryReconcileExpiredMoMoAsync(maCa, momoService, logger, ct);
        var items = await ReadOpenMoMoItemsAsync(maCa, ct);
        return Ok(new { success = true, maCa, items });
    }

    // ------------------------------------------------------
    // 3. TẠO GIAO DỊCH MOMO (DANG_CHO) — KHÔNG GIỮ DB TX KHI GỌI HTTP
    // ------------------------------------------------------
    [HttpPost("momo/create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMoMoPayment(
        [FromBody] SaleRequest r,
        [FromServices] IMoMoPaymentService momoService,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);

        if (r == null || string.IsNullOrWhiteSpace(r.Id) || !MaHoaDonRegex().IsMatch(r.Id) ||
            string.IsNullOrWhiteSpace(r.MaCa) ||
            r.Items == null || r.Items.Any(i => i == null || string.IsNullOrWhiteSpace(i.Id)))
            return RejectSale("Mã hóa đơn, ca hoặc sản phẩm không hợp lệ.");

        string customerId = string.IsNullOrWhiteSpace(r.MaKH) ? WalkIn : r.MaKH.Trim();
        var amounts = r.Payments;
        if (amounts == null || amounts.Count == 0 ||
            amounts.Any(p => p.Value is <= 0 or > 999999999999L ||
                p.Key is not ("TIENMAT" or "COD" or "CHUYENKHOAN" or "DIEMTHUONG" or "MOMO")))
            return RejectSale("Khoản thanh toán không hợp lệ.");

        if (amounts.ContainsKey("COD"))
            return RejectSale("Không kết hợp thanh toán COD với MoMo.");

        long momoAmount = amounts.GetValueOrDefault("MOMO");
        if (momoAmount < 1000)
            return RejectSale("Số tiền thanh toán MoMo tối thiểu là 1.000 ₫.");

        if (r.PaymentLines is { } parts)
        {
            if (parts.Length == 0 || parts.Any(p => p == null || string.IsNullOrWhiteSpace(p.Id)
                || p.Amount is <= 0 or > 999999999999L || (p.Id == "DIEMTHUONG" && p.Amount % 20000 != 0)))
                return RejectSale("Có dòng thanh toán không hợp lệ.");
            var sums = parts.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.Sum(p => (decimal)p.Amount));
            if (sums.Count != amounts.Count || amounts.Any(p => !sums.TryGetValue(p.Key, out var n) || n != p.Value))
                return RejectSale("Các dòng thanh toán không khớp với tổng từng phương thức.");
        }

        var shiftOwned = await db.CaBanHangs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.MaCa == r.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv, ct);
        if (shiftOwned == null) return StatusCode(403);

        if (!await CheckoutReady()) return CheckoutNotReady();

        await TryReconcileExpiredMoMoAsync(r.MaCa, momoService, logger, ct);

        var existingRows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {r.Id} OR ("MaCa" = {r.MaCa} AND "TrangThai" IN ('DANG_CHO','DA_THU_TIEN'))
            """).ToListAsync(ct);

        var sameOrder = existingRows.FirstOrDefault(x => x.MaHD == r.Id);
        if (sameOrder != null)
        {
            if (sameOrder.MaCa != r.MaCa)
                return Conflict(new { message = "Mã đơn đã thuộc ca bán hàng khác." });

            if (sameOrder.TrangThai == "DANG_CHO")
            {
                if (sameOrder.TienMoMo != momoAmount)
                    return Conflict(new { message = $"Mã đơn {sameOrder.MaHD} đã tạo giao dịch MoMo với số tiền khác." });

                var meta = ReadMoMoMeta(sameOrder.DuLieuDonHang);
                return Ok(new
                {
                    success = true,
                    orderId = sameOrder.MaHD,
                    status = sameOrder.TrangThai,
                    amount = sameOrder.TienMoMo,
                    qrData = sameOrder.MaQR,
                    payUrl = meta?.PayUrl,
                    deeplink = meta?.Deeplink,
                    expiresAtUtc = meta?.ExpiresAtUtc ?? sameOrder.ThoiGianTao.AddMinutes(10)
                });
            }

            if (sameOrder.TrangThai == "HOAN_TAT")
                return await OrderSnapshot(shiftOwned, r.Id, rights.CanReturn);

            return Conflict(new { message = $"Đơn {sameOrder.MaHD} đang ở trạng thái {sameOrder.TrangThai}. Vui lòng đối soát." });
        }

        var otherOpen = existingRows.FirstOrDefault(x => x.MaCa == r.MaCa && x.TrangThai is "DANG_CHO" or "DA_THU_TIEN");
        if (otherOpen != null)
        {
            var pendingItems = await ReadOpenMoMoItemsAsync(r.MaCa, ct);
            return Conflict(new
            {
                code = "WALLET_PENDING",
                message = $"Ca đang có giao dịch MoMo {otherOpen.MaHD} chưa đối soát.",
                momoPending = pendingItems
            });
        }

        if (shiftOwned.TrangThai != 1 || shiftOwned.ThoiGianDong != null)
            return RejectSale("Ca bán hàng đã đóng.");

        if (await db.HoaDons.AsNoTracking().AnyAsync(b => b.MaHD == r.Id, ct))
            return Conflict(new { message = "Hóa đơn đã tồn tại trên hệ thống." });

        var methods = amounts.Keys.ToArray();
        if (await db.PTThanhToans.CountAsync(p => p.TrangThai == 1 && methods.Contains(p.MaPTTT), ct) != methods.Length)
            return RejectSale("Có phương thức thanh toán đã ngừng hoạt động.");

        var customer = await db.KhachHangs.AsNoTracking().SingleOrDefaultAsync(k => k.MaKH == customerId, ct);
        if (customer == null) return RejectSale("Không tìm thấy khách hàng.");

        long redeemed = amounts.GetValueOrDefault("DIEMTHUONG");
        if (redeemed % 20000 != 0 || (redeemed > 0 && (customerId == WalkIn ||
            redeemed / 200 > customer.DiemKhaDung || redeemed / 200 > (long)customer.DiemTichLuy - customer.DiemSuDung)))
            return RejectSale("Điểm không đủ hoặc không phải bội số của 100.");

        var (dong, loi) = await KiemTraMatHang(st, r.Items);
        if (loi != null) return loi;

        decimal total = dong.Sum(d => d.ThanhTien);
        decimal paid = amounts.Values.Sum(v => (decimal)v);
        decimal change = paid - total;
        if (total <= 0 || change < 0 || change > amounts.GetValueOrDefault("TIENMAT"))
            return RejectSale("Đơn chưa đủ tiền (nhập tiền mặt/điểm trước rồi dùng MoMo cho phần còn lại) hoặc khoản ngoài tiền mặt vượt tổng đơn.");

        // Gọi MoMo Sandbox API trước (ngoài DB transaction)
        var init = await momoService.CreatePaymentAsync(r.Id, momoAmount, $"Thanh toan don {r.Id}", ct);
        if (!init.Success)
            return RejectSale(init.Message);

        var itemsOrdered = r.Items.OrderBy(x => x.Id, StringComparer.Ordinal);
        var paymentsOrdered = amounts.OrderBy(x => x.Key, StringComparer.Ordinal);
        var payloadObj = JsonNode.Parse(JsonSerializer.Serialize(new
        {
            MaKH = customerId,
            GhiChu = r.Note,
            SanPham = itemsOrdered.Select(i => new { MaSP = i.Id, SoLuong = i.Qty, DonGia = i.Price }),
            ThanhToan = paymentsOrdered.Select(p => new { MaPTTT = p.Key, SoTien = p.Value }),
            CacLanThanhToan = r.PaymentLines?.Select(p => new { MaPTTT = p.Id, SoTien = p.Amount })
        }))!.AsObject();

        payloadObj["SanPhamLucBan"] = JsonSerializer.SerializeToNode(dong.Select(d => d.LucBan));
        payloadObj["MoMoInfo"] = JsonSerializer.SerializeToNode(
            new MoMoMeta(init.RequestId, init.PayUrl, init.Deeplink, init.ExpiresAtUtc));
        var duLieuDonHang = payloadObj.ToJsonString();

        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."POS_DOISOATTHANHTOAN" ("MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","TrangThai")
                VALUES ({r.Id},{r.MaCa},{duLieuDonHang},{momoAmount},{init.QrData},'DANG_CHO')
                """, ct);
        }
        catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "23505" })
        {
            var pendingItems = await ReadOpenMoMoItemsAsync(r.MaCa, ct);
            return Conflict(new
            {
                code = "WALLET_PENDING",
                message = "Ca vừa phát sinh giao dịch MoMo khác. Vui lòng kiểm tra lại.",
                momoPending = pendingItems
            });
        }

        return Ok(new
        {
            success = true,
            orderId = r.Id,
            status = "DANG_CHO",
            amount = momoAmount,
            qrData = init.QrData,
            payUrl = init.PayUrl,
            deeplink = init.Deeplink,
            expiresAtUtc = init.ExpiresAtUtc
        });
    }

    // ------------------------------------------------------
    // 4. IPN WEBHOOK DO MÁY CHỦ MOMO GỌI (KHÔNG SESSION / KHÔNG ANTIFORGERY)
    // ------------------------------------------------------
    [HttpPost("momo-ipn")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> MoMoIpn(
        [FromBody] MoMoIpnPayload payload,
        [FromServices] IMoMoPaymentService momoService,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        if (payload == null || string.IsNullOrWhiteSpace(payload.OrderId))
            return BadRequest();

        if (!await momoService.VerifyIpnSignatureAsync(payload, ct))
        {
            logger.LogWarning("IPN MoMo sai chữ ký cho đơn {OrderId}", payload.OrderId);
            return Unauthorized(new { message = "Chữ ký MoMo không hợp lệ." });
        }

        try
        {
            await ProcessMoMoResultAsync(
                payload.OrderId,
                payload.ResultCode == 0,
                payload.ResultCode is not (0 or 1000 or 7000 or 7002 or 9000),
                payload.Amount,
                payload.TransId,
                logger,
                ct);
        }
        catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
        {
            logger.LogWarning(ex, "Xung đột transaction khi xử lý IPN MoMo đơn {OrderId}, yêu cầu gửi lại.", payload.OrderId);
            return StatusCode(503);
        }

        // MoMo yêu cầu HTTP 204 No Content khi nhận IPN thành công
        return NoContent();
    }

    // ------------------------------------------------------
    // 5. KIỂM TRA TRẠNG THÁI (POLLING + QUERY DỰ PHÒNG KHI IPN TRỄ)
    // ------------------------------------------------------
    [HttpGet("momo/status/{orderId}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMoMoStatus(
        string orderId,
        [FromServices] IMoMoPaymentService momoService,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);

        if (string.IsNullOrWhiteSpace(orderId) || !MaHoaDonRegex().IsMatch(orderId))
            return NotFound(new { message = "Mã giao dịch MoMo không hợp lệ." });

        var rows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {orderId}
            """).ToListAsync(ct);

        var row = rows.SingleOrDefault();
        if (row == null) return NotFound(new { message = "Không tìm thấy giao dịch MoMo." });

        var shift = await db.CaBanHangs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.MaCa == row.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv, ct);
        if (shift == null) return StatusCode(403);

        if (row.TrangThai == "DANG_CHO")
        {
            var meta = ReadMoMoMeta(row.DuLieuDonHang);
            var query = await momoService.QueryPaymentAsync(row.MaHD, meta?.RequestId ?? row.MaHD, ct);
            if (query.QueryOk && (query.IsPaid || query.IsFinalFailure))
            {
                try
                {
                    await ProcessMoMoResultAsync(row.MaHD, query.IsPaid, query.IsFinalFailure, query.Amount, query.TransId, logger, ct);
                }
                catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
                {
                    return StatusCode(503, new { message = "Đang đồng bộ giao dịch MoMo, vui lòng thử lại." });
                }

                row = (await db.Database.SqlQuery<MoMoSaleRow>($"""
                    SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
                    FROM public."POS_DOISOATTHANHTOAN"
                    WHERE "MaHD" = {orderId}
                    """).ToListAsync(ct)).Single();
            }
        }

        if (row.TrangThai == "HOAN_TAT")
            return await OrderSnapshot(shift, row.MaHD, rights.CanReturn);

        var info = ReadMoMoMeta(row.DuLieuDonHang);
        return Ok(new
        {
            state = row.TrangThai,
            id = row.MaHD,
            orderId = row.MaHD,
            status = row.TrangThai,
            amount = row.TienMoMo,
            transId = row.MaGiaoDichMoMo,
            qrData = row.MaQR,
            payUrl = info?.PayUrl,
            deeplink = info?.Deeplink,
            expiresAtUtc = info?.ExpiresAtUtc ?? row.ThoiGianTao.AddMinutes(10)
        });
    }

    // ------------------------------------------------------
    // 6. HỦY GIAO DỊCH CHỜ (HỎI MOMO TRƯỚC KHI ĐÓNG ĐƠN CHỜ)
    // ------------------------------------------------------
    [HttpPost("momo/cancel"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelMoMoPending(
        [FromBody] MoMoCancelRequest req,
        [FromServices] IMoMoPaymentService momoService,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);
        if (string.IsNullOrWhiteSpace(req?.OrderId)) return RejectSale("Thiếu mã đơn hàng.");

        var rows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {req.OrderId}
            """).ToListAsync(ct);
        var row = rows.SingleOrDefault();
        if (row == null) return NotFound(new { message = "Không tìm thấy giao dịch MoMo." });

        var shift = await db.CaBanHangs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.MaCa == row.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv, ct);
        if (shift == null) return StatusCode(403);

        if (row.TrangThai == "HOAN_TAT")
            return await OrderSnapshot(shift, row.MaHD, rights.CanReturn);

        if (row.TrangThai == "DA_THU_TIEN")
            return Conflict(new { status = "DA_THU_TIEN", message = "Đã thu tiền MoMo nhưng chờ đối soát, không thể hủy chờ." });

        if (row.TrangThai == "DANG_CHO")
        {
            var meta = ReadMoMoMeta(row.DuLieuDonHang);
            var query = await momoService.QueryPaymentAsync(row.MaHD, meta?.RequestId ?? row.MaHD, ct);

            if (query.IsPaid)
            {
                await ProcessMoMoResultAsync(row.MaHD, true, false, query.Amount, query.TransId, logger, ct);
                return Conflict(new { status = "HOAN_TAT", message = "Khách hàng đã thanh toán MoMo. Đang đồng bộ hóa đơn." });
            }

            if (!query.QueryOk)
                return StatusCode(502, new { message = "Không kiểm tra được trạng thái với MoMo. Vui lòng thử lại sau." });

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."POS_DOISOATTHANHTOAN"
                SET "TrangThai" = 'THAT_BAI'
                WHERE "MaHD" = {row.MaHD} AND "TrangThai" = 'DANG_CHO'
                """, ct);
        }

        return Ok(new { success = true, orderId = row.MaHD, status = "THAT_BAI" });
    }

    // ------------------------------------------------------
    // 7. CHỐT ĐƠN AN TOÀN (IDEMPOTENT + SAVEPOINT)
    // ------------------------------------------------------
    private async Task ProcessMoMoResultAsync(
        string orderId,
        bool isPaid,
        bool isFinalFailure,
        long amount,
        long transId,
        ILogger logger,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var rows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {orderId}
            FOR UPDATE
            """).ToListAsync(ct);

        var row = rows.SingleOrDefault();
        if (row == null || row.TrangThai == "HOAN_TAT")
        {
            await tx.CommitAsync(ct);
            return;
        }

        if (!isPaid)
        {
            if (isFinalFailure && row.TrangThai == "DANG_CHO")
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE public."POS_DOISOATTHANHTOAN"
                    SET "TrangThai" = 'THAT_BAI'
                    WHERE "MaHD" = {orderId} AND "TrangThai" = 'DANG_CHO'
                    """, ct);
            }
            await tx.CommitAsync(ct);
            return;
        }

        if (amount != row.TienMoMo)
        {
            logger.LogWarning("Số tiền MoMo lệch cho đơn {OrderId}: nhận {Got}, mong đợi {Expected}",
                orderId, amount, row.TienMoMo);
            await tx.CommitAsync(ct);
            return;
        }

        long? momoTrans = transId > 0 ? transId : null;

        // Đánh dấu DA_THU_TIEN trước savepoint để nếu kho/điểm lệch vẫn bảo toàn bằng chứng thu tiền
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."POS_DOISOATTHANHTOAN"
            SET "TrangThai" = 'DA_THU_TIEN',
                "MaGiaoDichMoMo" = COALESCE("MaGiaoDichMoMo", {momoTrans})
            WHERE "MaHD" = {orderId}
            """, ct);

        await tx.CreateSavepointAsync("before_finalize", ct);
        try
        {
            var root = JsonNode.Parse(row.DuLieuDonHang)!.AsObject();
            string customerId = root["MaKH"]?.GetValue<string>() ?? WalkIn;
            string? note = root["GhiChu"]?.GetValue<string>();

            var saleItems = root["SanPham"]!.AsArray().Select(n => new SaleLine(
                n!["MaSP"]!.GetValue<string>(),
                n["SoLuong"]!.GetValue<decimal>(),
                n["DonGia"]!.GetValue<decimal>())).ToArray();

            var amounts = root["ThanhToan"]!.AsArray().ToDictionary(
                n => n!["MaPTTT"]!.GetValue<string>(),
                n => n!["SoTien"]!.GetValue<long>());

            var shiftRows = await db.CaBanHangs.FromSqlInterpolated(
                $@"SELECT * FROM ""CABANHANG"" WHERE ""MaCa"" = {row.MaCa} FOR UPDATE").ToListAsync(ct);
            var shift = shiftRows.SingleOrDefault() ?? throw new InvalidOperationException("SHIFT_MISSING");

            if (await db.HoaDons.AsNoTracking().AnyAsync(h => h.MaHD == orderId, ct))
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE public."POS_DOISOATTHANHTOAN" SET "TrangThai" = 'HOAN_TAT' WHERE "MaHD" = {orderId}
                    """, ct);
                await tx.CommitAsync(ct);
                return;
            }

            var customer = await db.KhachHangs.AsNoTracking().SingleAsync(k => k.MaKH == customerId, ct);
            long redeemed = amounts.GetValueOrDefault("DIEMTHUONG");

            var (dong, loi) = await KiemTraMatHang(shift.MaST, saleItems);
            if (loi != null) throw new InvalidOperationException("BASKET_CHANGED");

            var lines = dong.Select(d => new ChiTietHoaDon
            {
                MaHD = orderId,
                MaSP = d.MaSP,
                SoLuong = d.SoLuong,
                DonGia = d.GiaBan,
                ThueSuat = d.ThueSuat,
                TienThue = d.TienThue,
                ThanhTien = d.ThanhTien,
                TrangThai = 1
            }).ToList();

            decimal total = lines.Sum(l => l.ThanhTien);
            decimal tax = lines.Sum(l => l.TienThue ?? 0m);
            decimal paid = amounts.Values.Sum(v => (decimal)v);
            decimal change = paid - total;
            if (total <= 0 || change < 0 || change > amounts.GetValueOrDefault("TIENMAT"))
                throw new InvalidOperationException("AMOUNT_MISMATCH");

            var now = GetVietnamTime();
            db.HoaDons.Add(new HoaDon
            {
                MaHD = orderId,
                MaCa = row.MaCa,
                MaKH = customerId,
                GhiChu = note,
                NgayLap = now,
                TrangThai = 1,
                NgayHoanThanh = now,
                TongTien = total,
                TongTienThue = tax,
                TongTienTruocThue = total - tax,
                TongTienThanhToan = paid,
                TienThua = change
            });
            shift.TongTienBan += total;
            await db.SaveChangesAsync(ct);

            db.ChiTietHoaDons.AddRange(lines);
            foreach (var p in amounts)
                db.ChiTietThanhToans.Add(new ChiTietThanhToan
                {
                    MaHD = orderId,
                    MaPTTT = p.Key,
                    SoTienThanhToan = p.Value
                });
            await db.SaveChangesAsync(ct);

            var soDongDaTru = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."SANPHAMTONKHO" AS kho
                SET "SoLuongTon" = COALESCE(kho."SoLuongTon", 0) - ct."SoLuongMua"
                FROM public."CHITIETHOADON" AS ct
                WHERE ct."MaHD" = {orderId} AND kho."MaST" = {shift.MaST} AND kho."MaSP" = ct."MaSP"
                """, ct);
            if (soDongDaTru != lines.Count)
                throw new InvalidOperationException("STOCK_UPDATE_MISMATCH");

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public."POS_DIEMHOADON" ("MaHD","MaKH","TienDoiDiem")
                VALUES ({orderId},{customerId},{redeemed})
                """, ct);

            var updated = await db.KhachHangs.AsNoTracking().SingleAsync(x => x.MaKH == customerId, ct);
            decimal earned = customerId == WalkIn ? 0m : decimal.Floor((total - redeemed) / 10000m);
            if (updated.DiemTichLuy != customer.DiemTichLuy + earned ||
                updated.DiemSuDung != customer.DiemSuDung + redeemed / 200 ||
                updated.DiemKhaDung != Math.Max(0, updated.DiemTichLuy - updated.DiemSuDung))
                throw new InvalidOperationException("POINT_MISMATCH");

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public."POS_DOISOATTHANHTOAN" SET "TrangThai" = 'HOAN_TAT' WHERE "MaHD" = {orderId}
                """, ct);
        }
        catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
        {
            throw;
        }
        catch (Exception ex)
        {
            await tx.RollbackToSavepointAsync("before_finalize", ct);
            db.ChangeTracker.Clear();
            logger.LogError(ex, "Đã thu tiền MoMo đơn {OrderId} (transId {TransId}) nhưng chốt đơn thất bại, giữ DA_THU_TIEN để đối soát.",
                orderId, momoTrans);
        }

        await tx.CommitAsync(ct);
    }

    // ------------------------------------------------------
    // 8. SINH ẢNH MÃ QR PNG TỪ BACKEND (DÙNG QRCoder)
    // ------------------------------------------------------
    [HttpGet("momo/qr/{orderId}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMoMoQrImage(string orderId, CancellationToken ct)
    {
        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);

        if (string.IsNullOrWhiteSpace(orderId) || !MaHoaDonRegex().IsMatch(orderId))
            return NotFound();

        var rows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {orderId}
            """).ToListAsync(ct);

        var row = rows.SingleOrDefault();
        if (row == null) return NotFound();

        var shift = await db.CaBanHangs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.MaCa == row.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv, ct);
        if (shift == null) return StatusCode(403);

        var meta = ReadMoMoMeta(row.DuLieuDonHang);
        var qrContent = !string.IsNullOrWhiteSpace(row.MaQR) ? row.MaQR : meta?.PayUrl;
        if (string.IsNullOrWhiteSpace(qrContent))
            return NotFound();

        using var generator = new QRCoder.QRCodeGenerator();
        using var qrData = generator.CreateQrCode(qrContent, QRCoder.QRCodeGenerator.ECCLevel.M);
        using var qrCode = new QRCoder.PngByteQRCode(qrData);
        return File(qrCode.GetGraphic(8), "image/png");
    }

    // ------------------------------------------------------
    // 9. TRANG RETURN AN TOÀN KHI MOMO REDIRECT VỀ
    // ------------------------------------------------------
    [HttpGet("momo-return")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult MoMoReturn(
        [FromQuery] string? orderId,
        [FromQuery] int? resultCode,
        [FromQuery] string? message)
    {
        var safeOrder = System.Net.WebUtility.HtmlEncode(orderId ?? string.Empty);
        var ok = resultCode == 0;
        var title = ok ? "Đã hoàn tất thao tác trên MoMo" : "Chưa hoàn tất thanh toán MoMo";
        var color = ok ? "#15803d" : "#b91c1c";
        var orderLine = string.IsNullOrEmpty(safeOrder)
            ? string.Empty
            : $"<p>Mã đơn: <strong>{safeOrder}</strong></p>";
        var desc = ok
            ? "Hệ thống đang đối soát giao dịch. Bạn có thể đóng tab này và kiểm tra trên cửa sổ MiniMart POS."
            : (string.IsNullOrWhiteSpace(message)
                ? "Giao dịch chưa được thanh toán hoặc đã hủy. Quay lại MiniMart POS để chọn cách khác hoặc bấm Hủy chờ."
                : System.Net.WebUtility.HtmlEncode(message));

        var html = $$"""
            <!doctype html>
            <html lang="vi">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width,initial-scale=1" />
              <title>{{title}}</title>
              <style>
                body{font-family:system-ui,-apple-system,sans-serif;background:#f8fafc;color:#0f172a;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0;padding:16px}
                .card{background:#fff;border:1px solid #e2e8f0;border-radius:14px;padding:24px;max-width:420px;width:100%;text-align:center;box-shadow:0 10px 30px rgba(15,23,42,.08)}
                h2{margin:0 0 8px;font-size:20px;color:{{color}}}
                p{font-size:14px;line-height:1.5;color:#334155;margin:8px 0}
                .btns{display:flex;gap:8px;justify-content:center;margin-top:16px;flex-wrap:wrap}
                button,a{padding:9px 14px;border-radius:8px;font-size:14px;font-weight:600;text-decoration:none;cursor:pointer;border:1px solid #cbd5e1;background:#f8fafc;color:#0f172a}
                .primary{background:#047857;border-color:#047857;color:#fff}
              </style>
            </head>
            <body>
              <div class="card">
                <h2>{{title}}</h2>
                {{orderLine}}
                <p>{{desc}}</p>
                <div class="btns">
                  <button type="button" class="primary" onclick="window.close()">Đóng tab</button>
                  <a href="/POSClient/MainScreen">Quay về MiniMart POS</a>
                </div>
              </div>
            </body>
            </html>
            """;
        return Content(html, "text/html; charset=utf-8");
    }

    // ------------------------------------------------------
    // 10. GIẢ LẬP KẾT QUẢ KHI CHƯA CÓ APP MOMO TEST (CHỈ DEVELOPMENT)
    // ------------------------------------------------------
    [HttpPost("momo/mock-result"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MockMoMoResult(
        [FromBody] MoMoMockRequest req,
        [FromServices] IWebHostEnvironment env,
        [FromServices] ILogger<POSShiftController> logger,
        CancellationToken ct)
    {
        if (!env.IsDevelopment()) return NotFound();

        var ctx = await GetContext();
        if (ctx == null) return Unauthorized();
        var (nv, st, pos, rights) = ctx.Value;
        if (!rights.CanSell) return StatusCode(403);

        if (req == null || string.IsNullOrWhiteSpace(req.OrderId) || !MaHoaDonRegex().IsMatch(req.OrderId))
            return RejectSale("Mã hóa đơn không hợp lệ.");

        var rows = await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {req.OrderId}
            """).ToListAsync(ct);
        var row = rows.SingleOrDefault();
        if (row == null) return NotFound(new { message = "Không tìm thấy giao dịch MoMo." });

        var shift = await db.CaBanHangs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.MaCa == row.MaCa && c.MaST == st && c.MaPOS == pos && c.MaNV == nv, ct);
        if (shift == null) return StatusCode(403);

        if (row.TrangThai != "DANG_CHO")
            return Conflict(new { status = row.TrangThai, message = $"Đơn đang ở trạng thái {row.TrangThai}." });

        try
        {
            var mockTransId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await ProcessMoMoResultAsync(row.MaHD, req.Success, !req.Success, row.TienMoMo, mockTransId, logger, ct);
        }
        catch (Exception ex) when (ex.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" })
        {
            return StatusCode(503, new { message = "Xung đột giao dịch DB, vui lòng thử lại." });
        }

        var after = (await db.Database.SqlQuery<MoMoSaleRow>($"""
            SELECT "MaHD","MaCa","DuLieuDonHang","TienMoMo","MaQR","MaGiaoDichMoMo","TrangThai","ThoiGianTao"
            FROM public."POS_DOISOATTHANHTOAN"
            WHERE "MaHD" = {req.OrderId}
            """).ToListAsync(ct)).Single();

        return Ok(new { success = true, orderId = after.MaHD, status = after.TrangThai });
    }
}