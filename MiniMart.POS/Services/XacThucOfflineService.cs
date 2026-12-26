using System;
using System.IO;
using System.Linq;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;

namespace MiniMart.POS.Services;

public sealed class XacThucOfflineService
{
    // 1. Khai báo cấu hình xác thực Offline
    private const int SoVongLap = 600000;
    private const int SoLanSaiToiDa = 5;
    private const int SoPhutTamKhoa = 5;
    private const int SoGioHieuLuc = 24;
    private static readonly object Khoa = new();

    private readonly string ThuMuc = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MiniMart.POS", "XacThucOffline");

    // 2. Cấu trúc dữ liệu tài khoản
    public sealed record TaiKhoan(
        string MaNV,
        string TenDN,
        string HoTen,
        string MaST,
        string MaPOS,
        Guid UUID,
        string[] Quyen);

    // 3. Cấu trúc dữ liệu xác thực lưu bằng DPAPI
    private sealed record BanGhi(
        TaiKhoan TaiKhoan,
        byte[] Salt,
        byte[] MaBam,
        DateTimeOffset XacThucLuc,
        DateTimeOffset HetHan,
        int SoLanSai,
        DateTimeOffset? KhoaDen,
        DateTimeOffset LanKiemTra,
        string? DuLieuKiemChung = null);

    // 4. Cấu trúc kết quả xác thực
    public sealed record KetQua(
        bool ThanhCong,
        string ThongBao,
        TaiKhoan? TaiKhoan = null);

    // 5. Tạo đường dẫn lưu tài khoản
    private string DuongDan(string tenDN, Guid uuid, string maST, string maPOS)
    {
        var khoa = JsonSerializer.Serialize(new[]
        {
            tenDN.Trim().ToUpperInvariant(),
            uuid.ToString("D"),
            maST,
            maPOS
        });

        var tenFile = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(khoa)));

        return Path.Combine(ThuMuc, tenFile + ".dat");
    }

    // 6. Kiểm tra thông tin tài khoản
    private static bool TaiKhoanHopLe(TaiKhoan? taiKhoan)
    {
        return taiKhoan != null &&
            !string.IsNullOrWhiteSpace(taiKhoan.MaNV) &&
            !string.IsNullOrWhiteSpace(taiKhoan.TenDN) &&
            !string.IsNullOrWhiteSpace(taiKhoan.MaST) &&
            !string.IsNullOrWhiteSpace(taiKhoan.MaPOS) &&
            taiKhoan.UUID != Guid.Empty &&
            taiKhoan.Quyen != null &&
            taiKhoan.Quyen.Contains("POS");
    }

    // 7. Tạo Password Hash cục bộ
    private static byte[] Bam(string matKhau, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            matKhau, salt, SoVongLap, HashAlgorithmName.SHA256, 32);
    }

    // 8. Đọc dữ liệu xác thực bằng DPAPI
    private static BanGhi Doc(string path)
    {
        byte[] raw = ProtectedData.Unprotect(
            File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);

        try
        {
            return JsonSerializer.Deserialize<BanGhi>(raw)
                ?? throw new InvalidDataException("Dữ liệu xác thực không hợp lệ!");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(raw);
        }
    }

    // 9. Lưu dữ liệu xác thực bằng DPAPI
    private void Ghi(string path, BanGhi banGhi)
    {
        Directory.CreateDirectory(ThuMuc);

        byte[] raw = JsonSerializer.SerializeToUtf8Bytes(banGhi);
        string tam = path + "." + Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            byte[] duLieuMaHoa = ProtectedData.Protect(
                raw, null, DataProtectionScope.CurrentUser);

            File.WriteAllBytes(tam, duLieuMaHoa);
            File.Move(tam, path, true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(raw);

            if (File.Exists(tam))
                File.Delete(tam);
        }
    }

    // 10. Kiểm chứng Password Hash ASP.NET Core Identity
    private static bool KiemChungMatKhau(string matKhau, string duLieuKiemChung)
    {
        byte[]? duLieu = null;
        byte[]? maBam = null;
        byte[]? salt = null;

        try
        {
            duLieu = Convert.FromBase64String(duLieuKiemChung);

            if (duLieu.Length == 0)
                return false;

            // 10.1. Password Hash Identity V2
            if (duLieu[0] == 0x00)
            {
                if (duLieu.Length != 49)
                    return false;

                salt = duLieu.AsSpan(1, 16).ToArray();

                maBam = Rfc2898DeriveBytes.Pbkdf2(
                    matKhau, salt, 1000, HashAlgorithmName.SHA1, 32);

                return CryptographicOperations.FixedTimeEquals(
                    maBam, duLieu.AsSpan(17, 32));
            }

            // 10.2. Password Hash Identity V3
            if (duLieu[0] != 0x01 || duLieu.Length < 13)
                return false;

            uint prf = BinaryPrimitives.ReadUInt32BigEndian(duLieu.AsSpan(1, 4));
            uint soVongLap = BinaryPrimitives.ReadUInt32BigEndian(duLieu.AsSpan(5, 4));
            uint doDaiSalt = BinaryPrimitives.ReadUInt32BigEndian(duLieu.AsSpan(9, 4));

            if (soVongLap == 0 || soVongLap > 2000000 ||
                doDaiSalt < 16 || doDaiSalt > 1024 ||
                doDaiSalt > duLieu.Length - 13)
                return false;

            int viTriMaBam = 13 + (int)doDaiSalt;
            int doDaiMaBam = duLieu.Length - viTriMaBam;

            if (doDaiMaBam < 16 || doDaiMaBam > 1024)
                return false;

            // 10.3. Xác định thuật toán Hash
            HashAlgorithmName thuatToan = prf switch
            {
                0 => HashAlgorithmName.SHA1,
                1 => HashAlgorithmName.SHA256,
                2 => HashAlgorithmName.SHA512,
                _ => default
            };

            if (string.IsNullOrEmpty(thuatToan.Name))
                return false;

            salt = duLieu.AsSpan(13, (int)doDaiSalt).ToArray();

            maBam = Rfc2898DeriveBytes.Pbkdf2(
                matKhau, salt, (int)soVongLap, thuatToan, doDaiMaBam);

            return CryptographicOperations.FixedTimeEquals(
                maBam, duLieu.AsSpan(viTriMaBam, doDaiMaBam));
        }
        catch (Exception ex) when (
            ex is FormatException or
            ArgumentException or
            CryptographicException)
        {
            return false;
        }
        finally
        {
            if (duLieu != null)
                CryptographicOperations.ZeroMemory(duLieu);

            if (maBam != null)
                CryptographicOperations.ZeroMemory(maBam);

            if (salt != null)
                CryptographicOperations.ZeroMemory(salt);
        }
    }

    // 11. Lưu dữ liệu xác thực nhận từ API
    // Chỉ gọi từ C# sau khi máy chủ xác thực thành công.
    public void LuuDuLieuKiemChung(
        TaiKhoan taiKhoan,
        string duLieuKiemChung,
        DateTimeOffset thoiGianMayChu,
        DateTimeOffset thoiGianHetHan)
    {
        if (!TaiKhoanHopLe(taiKhoan) ||
            string.IsNullOrWhiteSpace(duLieuKiemChung) ||
            duLieuKiemChung.Length > 8192 ||
            thoiGianHetHan <= thoiGianMayChu ||
            thoiGianHetHan > thoiGianMayChu.AddHours(SoGioHieuLuc))
        {
            throw new ArgumentException("Dữ liệu xác thực Offline không hợp lệ!");
        }

        var banGhi = new BanGhi(
            taiKhoan,
            Array.Empty<byte>(),
            Array.Empty<byte>(),
            thoiGianMayChu,
            thoiGianHetHan,
            0,
            null,
            thoiGianMayChu,
            duLieuKiemChung);

        lock (Khoa)
        {
            Ghi(DuongDan(taiKhoan.TenDN, taiKhoan.UUID,
                taiKhoan.MaST, taiKhoan.MaPOS), banGhi);
        }
    }

    // 12. Lưu tài khoản sau khi đăng nhập Online
    // Giữ tương thích với MainForm hiện tại.
    public void LuuSauDangNhapOnline(
        TaiKhoan taiKhoan,
        string matKhau,
        DateTimeOffset thoiGianMayChu)
    {
        if (!TaiKhoanHopLe(taiKhoan) ||
            string.IsNullOrWhiteSpace(matKhau) ||
            matKhau.Length > 1024)
        {
            throw new ArgumentException("Thông tin xác thực Online không hợp lệ!");
        }

        var salt = RandomNumberGenerator.GetBytes(32);
        var bam = Bam(matKhau, salt);

        try
        {
            var banGhi = new BanGhi(
                taiKhoan,
                salt,
                bam,
                thoiGianMayChu,
                thoiGianMayChu.AddHours(SoGioHieuLuc),
                0,
                null,
                thoiGianMayChu);

            lock (Khoa)
            {
                Ghi(DuongDan(taiKhoan.TenDN, taiKhoan.UUID,
                    taiKhoan.MaST, taiKhoan.MaPOS), banGhi);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bam);
            CryptographicOperations.ZeroMemory(salt);
        }
    }

    // 13. Kiểm tra tài khoản đã có dữ liệu xác thực
    public bool DaCoXacThuc(string tenDN, Guid uuid, string maST, string maPOS)
    {
        if (string.IsNullOrWhiteSpace(tenDN) ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS) ||
            uuid == Guid.Empty)
            return false;

        lock (Khoa)
        {
            try
            {
                var path = DuongDan(tenDN, uuid, maST, maPOS);

                if (!File.Exists(path))
                    return false;

                var banGhi = Doc(path);
                var hienTai = DateTimeOffset.UtcNow;

                return TaiKhoanHopLe(banGhi.TaiKhoan) &&
                    banGhi.TaiKhoan.UUID == uuid &&
                    banGhi.TaiKhoan.MaST == maST &&
                    banGhi.TaiKhoan.MaPOS == maPOS &&
                    string.Equals(banGhi.TaiKhoan.TenDN.Trim(), tenDN.Trim(),
                        StringComparison.OrdinalIgnoreCase) &&
                    hienTai >= banGhi.LanKiemTra &&
                    hienTai < banGhi.HetHan;
            }
            catch (Exception ex) when (
                ex is IOException or
                UnauthorizedAccessException or
                CryptographicException or
                JsonException or
                ArgumentException)
            {
                return false;
            }
        }
    }

    // 14. Cập nhật danh sách tài khoản Offline
    // Chỉ sử dụng danh sách đầy đủ nhận trực tiếp từ API qua HTTPS.
    // Không tạo dữ liệu xác thực cho tài khoản chưa có Password Hash.
    public void CapNhatDanhSachTaiKhoan(
        IEnumerable<TaiKhoan> danhSachTaiKhoan,
        Guid uuid,
        string maST,
        string maPOS)
    {
        ArgumentNullException.ThrowIfNull(danhSachTaiKhoan);

        if (uuid == Guid.Empty ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS))
        {
            throw new ArgumentException("Thông tin thiết bị POS không hợp lệ!");
        }

        var danhSachHopLe = danhSachTaiKhoan.ToList();

        if (danhSachHopLe.Any(x =>
            !TaiKhoanHopLe(x) ||
            x.UUID != uuid ||
            x.MaST != maST ||
            x.MaPOS != maPOS))
        {
            throw new ArgumentException("Danh sách tài khoản không hợp lệ!");
        }

        var taiKhoanTheoMaNV = danhSachHopLe.ToDictionary(x => x.MaNV);

        lock (Khoa)
        {
            if (!Directory.Exists(ThuMuc))
                return;

            foreach (var path in Directory.GetFiles(ThuMuc, "*.dat"))
            {
                BanGhi banGhi;

                try
                {
                    banGhi = Doc(path);
                }
                catch (Exception ex) when (
                    ex is IOException or
                    UnauthorizedAccessException or
                    CryptographicException or
                    JsonException or
                    ArgumentException)
                {
                    File.Delete(path);
                    continue;
                }

                // Chỉ cập nhật tài khoản thuộc POS hiện tại.
                if (banGhi.TaiKhoan.UUID != uuid ||
                    banGhi.TaiKhoan.MaST != maST ||
                    banGhi.TaiKhoan.MaPOS != maPOS)
                    continue;

                // Xóa tài khoản bị khóa, bị xóa hoặc mất quyền POS.
                if (!taiKhoanTheoMaNV.TryGetValue(
                    banGhi.TaiKhoan.MaNV, out var taiKhoanMoi))
                {
                    File.Delete(path);
                    continue;
                }

                // Tên đăng nhập thay đổi: yêu cầu xác thực Online lại.
                if (!string.Equals(
                    banGhi.TaiKhoan.TenDN.Trim(),
                    taiKhoanMoi.TenDN.Trim(),
                    StringComparison.Ordinal))
                {
                    File.Delete(path);
                    continue;
                }

                // Cập nhật thông tin và phân quyền mới.
                // Không tự gia hạn thời gian xác thực mật khẩu.
                Ghi(path, banGhi with
                {
                    TaiKhoan = taiKhoanMoi
                });
            }
        }
    }

    // 15. Xác thực đăng nhập Offline
    // MainForm phải kiểm tra máy chủ thực sự không truy cập được.
    public KetQua XacThuc(
        string tenDN,
        string matKhau,
        Guid uuid,
        string maST,
        string maPOS)
    {
        if (string.IsNullOrWhiteSpace(tenDN) ||
            string.IsNullOrEmpty(matKhau) ||
            tenDN.Length > 256 ||
            matKhau.Length > 1024 ||
            uuid == Guid.Empty ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS))
        {
            return new(false, "Thông tin đăng nhập không hợp lệ!");
        }

        lock (Khoa)
        {
            try
            {
                // 15.1. Đọc dữ liệu xác thực
                var path = DuongDan(tenDN, uuid, maST, maPOS);

                if (!File.Exists(path))
                {
                    return new(false,
                        "Tài khoản chưa có dữ liệu xác thực Offline trên POS này!");
                }

                var banGhi = Doc(path);
                var hienTai = DateTimeOffset.UtcNow;

                // 15.2. Kiểm tra tài khoản và thiết bị
                if (!TaiKhoanHopLe(banGhi.TaiKhoan) ||
                    banGhi.TaiKhoan.UUID != uuid ||
                    banGhi.TaiKhoan.MaST != maST ||
                    banGhi.TaiKhoan.MaPOS != maPOS ||
                    !string.Equals(
                        banGhi.TaiKhoan.TenDN.Trim(),
                        tenDN.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return new(false, "Thông tin tài khoản hoặc POS không hợp lệ!");
                }

                // 15.3. Kiểm tra thời hạn xác thực
                if (hienTai < banGhi.LanKiemTra ||
                    hienTai >= banGhi.HetHan)
                {
                    return new(false,
                        "Xác thực Offline hết hạn hoặc thời gian hệ thống không hợp lệ. Vui lòng đăng nhập Online!");
                }

                // 15.4. Kiểm tra trạng thái tạm khóa
                if (banGhi.KhoaDen.HasValue &&
                    hienTai < banGhi.KhoaDen.Value)
                {
                    return new(false,
                        "Tài khoản tạm khóa do nhập sai mật khẩu nhiều lần!");
                }

                // 15.5. Kiểm chứng mật khẩu
                bool matKhauDung;

                if (!string.IsNullOrWhiteSpace(banGhi.DuLieuKiemChung))
                {
                    // Kiểm chứng Password Hash nhận từ API.
                    matKhauDung = KiemChungMatKhau(
                        matKhau, banGhi.DuLieuKiemChung);
                }
                else
                {
                    // Tương thích dữ liệu xác thực cũ.
                    if (banGhi.Salt == null ||
                        banGhi.MaBam == null ||
                        banGhi.Salt.Length != 32 ||
                        banGhi.MaBam.Length != 32)
                    {
                        return new(false, "Dữ liệu xác thực Offline không hợp lệ!");
                    }

                    var bam = Bam(matKhau, banGhi.Salt);

                    try
                    {
                        matKhauDung = CryptographicOperations.FixedTimeEquals(
                            bam, banGhi.MaBam);
                    }
                    finally
                    {
                        CryptographicOperations.ZeroMemory(bam);
                    }
                }

                // 15.6. Xử lý đăng nhập thất bại
                if (!matKhauDung)
                {
                    int soLanSai = banGhi.KhoaDen.HasValue
                        ? 1
                        : banGhi.SoLanSai + 1;

                    Ghi(path, banGhi with
                    {
                        SoLanSai = soLanSai,
                        KhoaDen = soLanSai >= SoLanSaiToiDa
                            ? hienTai.AddMinutes(SoPhutTamKhoa)
                            : null,
                        LanKiemTra = hienTai
                    });

                    return new(false,
                        "Tên đăng nhập hoặc mật khẩu không chính xác!");
                }

                // 15.7. Đăng nhập thành công
                Ghi(path, banGhi with
                {
                    SoLanSai = 0,
                    KhoaDen = null,
                    LanKiemTra = hienTai
                });

                return new(true,
                    "Đăng nhập Offline thành công!",
                    banGhi.TaiKhoan);
            }
            catch (Exception ex) when (
                ex is IOException or
                UnauthorizedAccessException or
                CryptographicException or
                JsonException or
                ArgumentException)
            {
                return new(false,
                    "Không thể xác thực dữ liệu Offline. Vui lòng đăng nhập Online!");
            }
        }
    }

    // 16. Xóa dữ liệu xác thực của một tài khoản
    public void XoaTaiKhoan(
        string tenDN,
        Guid uuid,
        string maST,
        string maPOS)
    {
        lock (Khoa)
        {
            var path = DuongDan(tenDN, uuid, maST, maPOS);

            if (File.Exists(path))
                File.Delete(path);
        }
    }

    // 17. Xóa dữ liệu xác thực Offline theo phạm vi POS cũ
    // Chỉ gọi sau khi tầng điều phối xác minh quyền, trạng thái POS
    // và bảo đảm không còn giao dịch chưa đồng bộ.
    public int XoaTheoPOS(Guid uuid, string maST, string maPOS)
    {
        if (uuid == Guid.Empty ||
            uuid == Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff") ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS))
        {
            throw new ArgumentException("Thông tin POS cần xóa không hợp lệ!");
        }

        lock (Khoa)
        {
            if (!Directory.Exists(ThuMuc))
                return 0;

            // 17.1. Kiểm tra toàn bộ bản ghi trước khi bắt đầu xóa.
            // Nếu không đọc được bản ghi, dừng lại thay vì xóa nhầm.
            var danhSachXoa = new List<string>();

            foreach (var path in Directory.GetFiles(ThuMuc, "*.dat"))
            {
                var banGhi = Doc(path);
                var taiKhoan = banGhi.TaiKhoan;

                if (taiKhoan == null || taiKhoan.UUID == Guid.Empty ||
                    string.IsNullOrWhiteSpace(taiKhoan.MaST) ||
                    string.IsNullOrWhiteSpace(taiKhoan.MaPOS))
                {
                    throw new InvalidDataException("Không xác định được phạm vi dữ liệu xác thực Offline!");
                }

                if (taiKhoan.UUID == uuid &&
                    taiKhoan.MaST == maST &&
                    taiKhoan.MaPOS == maPOS)
                {
                    danhSachXoa.Add(path);
                }
            }

            // 17.2. Chỉ xóa bản ghi thuộc đúng POS cũ.
            // Lỗi I/O được chuyển lên tầng gọi; có thể thử lại an toàn.
            foreach (var path in danhSachXoa)
            {
                File.Delete(path);
            }

            return danhSachXoa.Count;
        }
    }

    // 18. Xóa toàn bộ dữ liệu xác thực Offline
    // Chỉ gọi khi giải phóng POS thành công và không còn giao dịch chờ.
    public void XoaTatCa()
    {
        lock (Khoa)
        {
            if (Directory.Exists(ThuMuc))
                Directory.Delete(ThuMuc, true);
        }
    }
}