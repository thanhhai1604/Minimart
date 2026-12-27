using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniMart.Web.Data;
using Npgsql;

namespace MiniMart.Web.Services.MoMo;

public sealed record SaveMoMoConfigInput(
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

public interface IMoMoConfigService
{
    Task<MoMoRuntimeConfig> GetActiveConfigAsync(CancellationToken ct = default);
    Task<MoMoRuntimeConfig> SaveConfigAsync(SaveMoMoConfigInput input, string updatedBy, CancellationToken ct = default);
}

public sealed class MoMoConfigService(
    MiniMartDbContext db,
    IOptions<MoMoOptions> options,
    IDataProtectionProvider dataProtectionProvider,
    ILogger<MoMoConfigService> logger) : IMoMoConfigService
{
    private readonly IDataProtector _protector =
        dataProtectionProvider.CreateProtector("MiniMart.POS.MoMo.SecretKey.v1");

    private sealed class MoMoConfigRow
    {
        public int Id { get; set; }
        public string PartnerCode { get; set; } = string.Empty;
        public string AccessKey { get; set; } = string.Empty;
        public string SecretKeyBaoVe { get; set; } = string.Empty;
        public string CreateEndpoint { get; set; } = string.Empty;
        public string QueryEndpoint { get; set; } = string.Empty;
        public string RedirectUrl { get; set; } = string.Empty;
        public string IpnUrl { get; set; } = string.Empty;
        public string RequestType { get; set; } = string.Empty;
        public int TimeoutMinutes { get; set; }
        public DateTimeOffset CapNhatLuc { get; set; }
        public string? NguoiCapNhat { get; set; }
    }

    private async Task<bool> IsMoMoEnabledInDbAsync(CancellationToken ct)
    {
        try
        {
            return await db.Database.SqlQueryRaw<bool>("""
                SELECT COALESCE("TrangThai" = 1, false) AS "Value"
                FROM public."PTTHANHTOAN"
                WHERE "MaPTTT" = 'MOMO'
                LIMIT 1
                """).FirstOrDefaultAsync(ct);
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            logger.LogWarning("Chưa tìm thấy bảng PTTHANHTOAN khi kiểm tra trạng thái MoMo.");
            return false;
        }
    }

    private MoMoRuntimeConfig FromAppSettings(bool enabled)
    {
        var o = options.Value;
        return new MoMoRuntimeConfig(
            Enabled: enabled,
            Source: "appsettings",
            PartnerCode: (o.PartnerCode ?? string.Empty).Trim(),
            AccessKey: (o.AccessKey ?? string.Empty).Trim(),
            SecretKey: (o.SecretKey ?? string.Empty).Trim(),
            CreateEndpoint: (o.CreateEndpoint ?? string.Empty).Trim(),
            QueryEndpoint: (o.QueryEndpoint ?? string.Empty).Trim(),
            RedirectUrl: (o.RedirectUrl ?? string.Empty).Trim(),
            IpnUrl: (o.IpnUrl ?? string.Empty).Trim(),
            RequestType: string.IsNullOrWhiteSpace(o.RequestType) ? "captureWallet" : o.RequestType.Trim(),
            TimeoutMinutes: Math.Clamp(o.TimeoutMinutes <= 0 ? 10 : o.TimeoutMinutes, 2, 30),
            UpdatedAt: null,
            UpdatedBy: null);
    }

    public async Task<MoMoRuntimeConfig> GetActiveConfigAsync(CancellationToken ct = default)
    {
        var momoEnabled = await IsMoMoEnabledInDbAsync(ct);

        try
        {
            var rows = await db.Database.SqlQueryRaw<MoMoConfigRow>("""
                SELECT "Id","PartnerCode","AccessKey","SecretKeyBaoVe",
                       "CreateEndpoint","QueryEndpoint","RedirectUrl","IpnUrl",
                       "RequestType","TimeoutMinutes","CapNhatLuc","NguoiCapNhat"
                FROM public."POS_CAUHINHMOMO"
                WHERE "Id" = 1
                """).ToListAsync(ct);

            var row = rows.SingleOrDefault();
            if (row == null) return FromAppSettings(momoEnabled);

            var secret = string.Empty;
            if (!string.IsNullOrWhiteSpace(row.SecretKeyBaoVe))
            {
                try
                {
                    secret = _protector.Unprotect(row.SecretKeyBaoVe);
                }
                catch (CryptographicException ex)
                {
                    logger.LogWarning(ex, "Không giải mã được SecretKey trong POS_CAUHINHMOMO. Hãy nhập lại SecretKey ở màn hình Cấu hình POS.");
                }
            }

            return new MoMoRuntimeConfig(
                Enabled: momoEnabled,
                Source: "database",
                PartnerCode: row.PartnerCode.Trim(),
                AccessKey: row.AccessKey.Trim(),
                SecretKey: secret,
                CreateEndpoint: row.CreateEndpoint.Trim(),
                QueryEndpoint: row.QueryEndpoint.Trim(),
                RedirectUrl: row.RedirectUrl.Trim(),
                IpnUrl: row.IpnUrl.Trim(),
                RequestType: string.IsNullOrWhiteSpace(row.RequestType) ? "captureWallet" : row.RequestType.Trim(),
                TimeoutMinutes: Math.Clamp(row.TimeoutMinutes, 2, 30),
                UpdatedAt: row.CapNhatLuc,
                UpdatedBy: row.NguoiCapNhat);
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            logger.LogWarning("Chưa tạo bảng POS_CAUHINHMOMO, đang dùng tạm cấu hình từ appsettings.");
            return FromAppSettings(momoEnabled);
        }
    }

    public async Task<MoMoRuntimeConfig> SaveConfigAsync(
        SaveMoMoConfigInput input,
        string updatedBy,
        CancellationToken ct = default)
    {
        var current = await GetActiveConfigAsync(ct);

        var secretToSave = string.IsNullOrWhiteSpace(input.SecretKey)
            ? current.SecretKey
            : input.SecretKey.Trim();

        var protectedSecret = string.IsNullOrWhiteSpace(secretToSave)
            ? string.Empty
            : _protector.Protect(secretToSave);

        var timeout = Math.Clamp(input.TimeoutMinutes, 2, 30);
        var requestType = string.IsNullOrWhiteSpace(input.RequestType)
            ? "captureWallet"
            : input.RequestType.Trim();

        var now = DateTimeOffset.UtcNow;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public."POS_CAUHINHMOMO" (
                "Id","PartnerCode","AccessKey","SecretKeyBaoVe",
                "CreateEndpoint","QueryEndpoint","RedirectUrl","IpnUrl",
                "RequestType","TimeoutMinutes","CapNhatLuc","NguoiCapNhat"
            )
            VALUES (
                1,{input.PartnerCode.Trim()},{input.AccessKey.Trim()},{protectedSecret},
                {input.CreateEndpoint.Trim()},{input.QueryEndpoint.Trim()},{input.RedirectUrl.Trim()},{input.IpnUrl.Trim()},
                {requestType},{timeout},{now},{updatedBy}
            )
            ON CONFLICT ("Id") DO UPDATE SET
                "PartnerCode" = EXCLUDED."PartnerCode",
                "AccessKey" = EXCLUDED."AccessKey",
                "SecretKeyBaoVe" = EXCLUDED."SecretKeyBaoVe",
                "CreateEndpoint" = EXCLUDED."CreateEndpoint",
                "QueryEndpoint" = EXCLUDED."QueryEndpoint",
                "RedirectUrl" = EXCLUDED."RedirectUrl",
                "IpnUrl" = EXCLUDED."IpnUrl",
                "RequestType" = EXCLUDED."RequestType",
                "TimeoutMinutes" = EXCLUDED."TimeoutMinutes",
                "CapNhatLuc" = EXCLUDED."CapNhatLuc",
                "NguoiCapNhat" = EXCLUDED."NguoiCapNhat"
            """, ct);

        return await GetActiveConfigAsync(ct);
    }
}