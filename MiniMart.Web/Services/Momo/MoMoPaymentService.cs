using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace MiniMart.Web.Services.MoMo;

public interface IMoMoPaymentService
{
    Task<MoMoPaymentInitResult> CreatePaymentAsync(
        string orderId,
        long amountVnd,
        string orderInfo,
        CancellationToken ct = default);

    Task<MoMoTransactionStatusResult> QueryPaymentAsync(
        string orderId,
        string requestId,
        CancellationToken ct = default);

    Task<bool> VerifyIpnSignatureAsync(
        MoMoIpnPayload payload,
        CancellationToken ct = default);
}

public sealed class MoMoPaymentService(
    IMoMoConfigService configService,
    IHttpClientFactory httpClientFactory,
    ILogger<MoMoPaymentService> logger) : IMoMoPaymentService
{
    private static string? ValidateEndpoint(string url, string fieldName)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http"))
            return $"{fieldName} không phải URL hợp lệ.";

        if (uri.Host.Equals("momo.vn", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("www.momo.vn", StringComparison.OrdinalIgnoreCase))
            return $"{fieldName} đang trỏ vào trang chủ momo.vn. Hãy dùng endpoint API (vd: https://test-payment.momo.vn/v2/gateway/api/create).";

        return null;
    }

    public async Task<MoMoPaymentInitResult> CreatePaymentAsync(
        string orderId,
        long amountVnd,
        string orderInfo,
        CancellationToken ct = default)
    {
        var cfg = await configService.GetActiveConfigAsync(ct);
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(cfg.TimeoutMinutes);
        var requestId = $"{orderId}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

        if (!cfg.Enabled)
            return new(false, orderId, requestId, null, null, null, -1,
                "Thanh toán MoMo đang bị tắt trong Cấu hình POS.", expiresAt);

        if (!cfg.HasCredentials)
            return new(false, orderId, requestId, null, null, null, -2,
                "Chưa cấu hình đầy đủ PartnerCode, AccessKey, SecretKey, Endpoint, RedirectUrl hoặc IpnUrl.", expiresAt);

        var endpointError = ValidateEndpoint(cfg.CreateEndpoint, "CreateEndpoint");
        if (endpointError != null)
            return new(false, orderId, requestId, null, null, null, -2, endpointError, expiresAt);

        if (amountVnd < 1000)
            return new(false, orderId, requestId, null, null, null, -1,
                "Số tiền thanh toán MoMo tối thiểu là 1.000 ₫.", expiresAt);

        var safeOrderInfo = string.IsNullOrWhiteSpace(orderInfo)
            ? $"Thanh toan don hang {orderId}"
            : orderInfo.Trim();
        const string extraData = "";

        // Chuỗi ký HMAC-SHA256 theo thứ tự bảng chữ cái (a-z) của MoMo API v2
        var rawSignature =
            $"accessKey={cfg.AccessKey}" +
            $"&amount={amountVnd}" +
            $"&extraData={extraData}" +
            $"&ipnUrl={cfg.IpnUrl}" +
            $"&orderId={orderId}" +
            $"&orderInfo={safeOrderInfo}" +
            $"&partnerCode={cfg.PartnerCode}" +
            $"&redirectUrl={cfg.RedirectUrl}" +
            $"&requestId={requestId}" +
            $"&requestType={cfg.RequestType}";

        var body = new MoMoCreateRequest
        {
            PartnerCode = cfg.PartnerCode,
            RequestId = requestId,
            Amount = amountVnd,
            OrderId = orderId,
            OrderInfo = safeOrderInfo,
            RedirectUrl = cfg.RedirectUrl,
            IpnUrl = cfg.IpnUrl,
            ExtraData = extraData,
            RequestType = cfg.RequestType,
            Lang = "vi",
            Signature = ComputeHmacSha256(rawSignature, cfg.SecretKey)
        };

        try
        {
            var client = httpClientFactory.CreateClient("MoMo");
            using var res = await client.PostAsJsonAsync(cfg.CreateEndpoint, body, ct);
            var rawText = await res.Content.ReadAsStringAsync(ct);

            MoMoCreateResponse? data = null;
            try
            {
                data = System.Text.Json.JsonSerializer.Deserialize<MoMoCreateResponse>(rawText);
            }
            catch (System.Text.Json.JsonException)
            {
                logger.LogWarning("MoMo create trả nội dung không phải JSON (HTTP {Status}): {Preview}",
                    (int)res.StatusCode, rawText.Length > 200 ? rawText[..200] : rawText);
            }

            if (data == null)
                return new(false, orderId, requestId, null, null, null, -3,
                    $"Cổng MoMo không trả JSON hợp lệ (HTTP {(int)res.StatusCode}). Kiểm tra lại CreateEndpoint.", expiresAt);

            if (res.IsSuccessStatusCode && data.ResultCode == 0)
            {
                var qr = !string.IsNullOrWhiteSpace(data.QrCodeUrl) ? data.QrCodeUrl : data.PayUrl;
                return new(true, orderId, requestId, qr, data.PayUrl, data.Deeplink,
                    data.ResultCode, data.Message ?? "Thành công", expiresAt);
            }

            logger.LogWarning("MoMo create lỗi {OrderId}: HTTP {Status}, Code {Code}, Msg {Msg}",
                orderId, (int)res.StatusCode, data.ResultCode, data.Message);

            return new(false, orderId, requestId, null, null, null, data.ResultCode,
                data.Message ?? $"MoMo từ chối giao dịch (mã {data.ResultCode}).", expiresAt);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "Lỗi mạng khi gọi MoMo create cho {OrderId}", orderId);
            return new(false, orderId, requestId, null, null, null, -4,
                "Không kết nối được cổng MoMo. Kiểm tra mạng hoặc CreateEndpoint.", expiresAt);
        }
    }

    public async Task<MoMoTransactionStatusResult> QueryPaymentAsync(
        string orderId,
        string requestId,
        CancellationToken ct = default)
    {
        var cfg = await configService.GetActiveConfigAsync(ct);
        if (!cfg.HasCredentials || ValidateEndpoint(cfg.QueryEndpoint, "QueryEndpoint") != null)
            return new(false, false, false, true, -2, 0, 0, "Cấu hình QueryEndpoint MoMo chưa hợp lệ.");

        var queryReqId = string.IsNullOrWhiteSpace(requestId) ? orderId : requestId;
        var rawSignature =
            $"accessKey={cfg.AccessKey}" +
            $"&orderId={orderId}" +
            $"&partnerCode={cfg.PartnerCode}" +
            $"&requestId={queryReqId}";

        var body = new MoMoQueryRequest
        {
            PartnerCode = cfg.PartnerCode,
            RequestId = queryReqId,
            OrderId = orderId,
            Lang = "vi",
            Signature = ComputeHmacSha256(rawSignature, cfg.SecretKey)
        };

        try
        {
            var client = httpClientFactory.CreateClient("MoMo");
            using var res = await client.PostAsJsonAsync(cfg.QueryEndpoint, body, ct);
            var data = await res.Content.ReadFromJsonAsync<MoMoQueryResponse>(cancellationToken: ct);

            if (data == null)
                return new(false, false, false, true, -3, 0, 0, "Không đọc được phản hồi query từ MoMo.");

            var isPaid = data.ResultCode == 0;
            var isPending = data.ResultCode is 1000 or 7000 or 7002 or 9000;
            var isFinalFailure = !isPaid && !isPending;

            return new(true, isPaid, isFinalFailure, isPending,
                data.ResultCode, data.Amount, data.TransId, data.Message ?? string.Empty);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "Lỗi mạng khi gọi MoMo query cho {OrderId}", orderId);
            return new(false, false, false, true, -4, 0, 0, "Lỗi kết nối khi tra soát MoMo.");
        }
    }

    public async Task<bool> VerifyIpnSignatureAsync(MoMoIpnPayload payload, CancellationToken ct = default)
    {
        var cfg = await configService.GetActiveConfigAsync(ct);
        if (!cfg.HasCredentials || string.IsNullOrWhiteSpace(payload.Signature))
            return false;

        if (!string.Equals(payload.PartnerCode, cfg.PartnerCode, StringComparison.Ordinal))
            return false;

        var rawSignature =
            $"accessKey={cfg.AccessKey}" +
            $"&amount={payload.Amount}" +
            $"&extraData={payload.ExtraData ?? string.Empty}" +
            $"&message={payload.Message ?? string.Empty}" +
            $"&orderId={payload.OrderId ?? string.Empty}" +
            $"&orderInfo={payload.OrderInfo ?? string.Empty}" +
            $"&orderType={payload.OrderType ?? string.Empty}" +
            $"&partnerCode={payload.PartnerCode ?? string.Empty}" +
            $"&payType={payload.PayType ?? string.Empty}" +
            $"&requestId={payload.RequestId ?? string.Empty}" +
            $"&responseTime={payload.ResponseTime}" +
            $"&resultCode={payload.ResultCode}" +
            $"&transId={payload.TransId}";

        var expected = Encoding.UTF8.GetBytes(ComputeHmacSha256(rawSignature, cfg.SecretKey));
        var actual = Encoding.UTF8.GetBytes(payload.Signature.Trim().ToLowerInvariant());

        return expected.Length == actual.Length &&
               CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static string ComputeHmacSha256(string rawData, string secretKey)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(rawData))).ToLowerInvariant();
    }
}