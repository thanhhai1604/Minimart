using System.Collections.Concurrent;
using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.DTOs;
using MiniMart.Web.Models;
namespace MiniMart.Web.Services;
public sealed class POSDongBoService(MiniMartDbContext db)
{
    // 1. Cấu hình đồng bộ
    private const int PhienBanCauTruc = 2;
    private const int KichThuocTrangToiDa = 5000;
    private const int KichThuocDeltaToiDa = 1000;
    private const string QuyenXoaDuLieuCucBo =
        "POS_DL_XOADULIEUCUCBO";
    private static readonly TimeSpan MuiGioVietNam =
        TimeSpan.FromHours(7);
    private static readonly TimeSpan ThoiHanPhienDongBo =
        TimeSpan.FromMinutes(30);
    private static readonly string[] DanhSachBang =
    [
        "SIEUTHI",
        "POS",
        "NHANVIEN",
        "VAITRO",
        "PHANQUYEN",
        "VAITRO_PHANQUYEN",
        "DANHMUC",
        "THUE",
        "SANPHAM",
        "SANPHAMTONKHO",
        "PTTHANHTOAN",
        "KHACHHANG",
        "CABANHANG",
        "TIENDAUCA",
        "HOADON",
        "CHITIETHOADON",
        "CHITIETTHANHTOAN",
        "TRAHANG",
        "CHITIETTRAHANG"
    ];
    // 2. Thông tin phiên Full Sync
    private sealed class PhienFullSync
    {
        public Guid MaPhienDongBo { get; init; }
        public string MaNV { get; init; } = string.Empty;
        public string MaST { get; init; } = string.Empty;
        public string MaPOS { get; init; } = string.Empty;
        public Guid UUID { get; init; }
        public long PhienBanMucTieu { get; init; }
        public DateTimeOffset ThoiGianHetHan { get; init; }
        public POSThongTinDongBoDTO ThongTin { get; init; } = new();
        public Dictionary<string, JsonElement> DuLieu { get; init; } = [];
        public Dictionary<string, int> ViTriDongBo { get; } = [];
        public HashSet<string> BangDaHoanThanh { get; } = [];
        public object KhoaDongBo { get; } = new();
    }
    // 2.1. Danh sách các phiên Full Sync đang hoạt động
    private static readonly ConcurrentDictionary<Guid, PhienFullSync>
        DanhSachPhien = new();
    // 3. Xử lý thời gian GMT+7
    private static DateTimeOffset LayThoiGianMayChu()
    {
        return DateTimeOffset.UtcNow.ToOffset(MuiGioVietNam);
    }
    private static DateTimeOffset ChuyenThoiGian(DateTime thoiGian)
    {
        return new DateTimeOffset(
            DateTime.SpecifyKind(
                thoiGian,
                DateTimeKind.Unspecified),
            MuiGioVietNam);
    }
    private static DateTimeOffset? ChuyenThoiGianNullable(
        DateTime? thoiGian)
    {
        return thoiGian.HasValue
            ? ChuyenThoiGian(thoiGian.Value)
            : null;
    }
    // 4. Kiểm tra thiết bị và quyền truy cập
    private async Task KiemTraThietBiAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(maNV) ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS) ||
            uuid == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Thông tin định danh POS không hợp lệ!");
        }
        var posHopLe = await db.POS.AsNoTracking().AnyAsync(x =>
            x.MaST == maST &&
            x.MaPOS == maPOS &&
            x.UUID == uuid &&
            x.TrangThai == 1, ct);
        var sieuThiHopLe = await db.SieuThis.AsNoTracking().AnyAsync(x =>
            x.MaST == maST &&
            x.TrangThai == 1, ct);
        var nhanVienHopLe = await db.NhanViens.AsNoTracking().AnyAsync(x =>
            x.MaNV == maNV &&
            x.TrangThai == 1 &&
            (x.MaST == null || x.MaST == maST) &&
            db.VaiTroPhanQuyens.Any(q =>
                q.MaVaiTro == x.MaVaiTro &&
                q.MaPQ == "POS"), ct);
        if (!posHopLe || !sieuThiHopLe || !nhanVienHopLe)
        {
            throw new UnauthorizedAccessException(
                "Phiên đăng nhập hoặc cấu hình POS không hợp lệ!");
        }
    }
    // 5. Lấy thông tin phiên bản dữ liệu
    private async Task<POSThongTinDongBoDTO> LayThongTinDongBoAsync(
        string maST,
        string maPOS,
        Guid uuid,
        CancellationToken ct)
    {
        var phienBan = await db.POSPhienBanDuLieus
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.MaPhienBan == 1, ct)
            ?? throw new InvalidOperationException(
                "Không tìm thấy thông tin phiên bản dữ liệu POS!");
        return new POSThongTinDongBoDTO
        {
            UUID = uuid,
            MaST = maST,
            MaPOS = maPOS,
            PhienBanCauTruc = PhienBanCauTruc,
            PhienBanDuLieu = phienBan.PhienBan,
            PhienBanToiThieu = phienBan.PhienBanToiThieu,
            ThoiGianMayChu = LayThoiGianMayChu()
        };
    }
    // 6. Kiểm tra phiên bản khi Login Online hoặc Manual Sync
    public async Task<POSKiemTraPhienBanResponse> KiemTraPhienBanAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        POSKiemTraPhienBanRequest yeuCau,
        CancellationToken ct = default)
    {
        await using var giaoDich =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead, ct);
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        var thongTin =
            await LayThongTinDongBoAsync(maST, maPOS, uuid, ct);
        var ketQua = new POSKiemTraPhienBanResponse
        {
            ThanhCong = true,
            ThongTin = thongTin
        };
        if (!yeuCau.DaDongBoLanDau ||
            yeuCau.PhienBanCauTruc != PhienBanCauTruc ||
            yeuCau.PhienBanHienTai < thongTin.PhienBanToiThieu ||
            yeuCau.PhienBanHienTai > thongTin.PhienBanDuLieu)
        {
            ketQua.CanDongBo = true;
            ketQua.CanDongBoToanBo = true;
            ketQua.LoaiDongBo = POSLoaiDongBo.Full;
            ketQua.ThongBao = "Cần đồng bộ toàn bộ dữ liệu.";
        }
        else if (yeuCau.PhienBanHienTai < thongTin.PhienBanDuLieu)
        {
            ketQua.CanDongBo = true;
            ketQua.CanDongBoToanBo = false;
            ketQua.LoaiDongBo = POSLoaiDongBo.Delta;
            ketQua.ThongBao = "Có dữ liệu mới cần đồng bộ.";
        }
        else
        {
            ketQua.CanDongBo = false;
            ketQua.CanDongBoToanBo = false;
            ketQua.LoaiDongBo = string.Empty;
            ketQua.ThongBao = "Dữ liệu đã được cập nhật.";
        }
        await giaoDich.CommitAsync(ct);
        return ketQua;
    }
    // 7. Tạo Snapshot dữ liệu nhất quán của 19 bảng
    public async Task<POSDuLieuDongBoDTO> TaiDuLieuAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        CancellationToken ct = default)
    {
        await using var giaoDich =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead, ct);
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        var ketQua = new POSDuLieuDongBoDTO
        {
            ThongTin =
                await LayThongTinDongBoAsync(maST, maPOS, uuid, ct)
        };
        void Luu<T>(string tenBang, T duLieu)
        {
            ketQua.DuLieu.Add(
                tenBang,
                JsonSerializer.SerializeToElement(duLieu));
        }
        // 7.1. SIEUTHI
        Luu("SIEUTHI", await db.SieuThis.AsNoTracking()
            .Where(x => x.MaST == maST && x.TrangThai == 1)
            .OrderBy(x => x.MaST)
            .Select(x => new
            {
                x.MaST,
                x.TenST,
                x.DiaChi,
                x.SoDT,
                x.TrangThai
            }).ToListAsync(ct));
        // 7.2. POS
        Luu("POS", await db.POS.AsNoTracking()
            .Where(x =>
                x.MaST == maST &&
                x.MaPOS == maPOS &&
                x.UUID == uuid &&
                x.TrangThai == 1)
            .Select(x => new
            {
                x.MaST,
                x.MaPOS,
                x.TenPOS,
                x.UUID,
                TrangThaiSuDung = x.TrangThai
            }).ToListAsync(ct));
        // 7.3. NHANVIEN
        // Không tải mật khẩu hoặc password hash.
        var nhanVien = db.NhanViens.AsNoTracking()
            .Where(x =>
                x.TrangThai == 1 &&
                (x.MaST == null || x.MaST == maST) &&
                db.VaiTroPhanQuyens.Any(q =>
                    q.MaVaiTro == x.MaVaiTro &&
                    q.MaPQ == "POS"));
        Luu("NHANVIEN", await nhanVien
            .OrderBy(x => x.MaNV)
            .Select(x => new
            {
                x.MaNV,
                x.HoTen,
                x.TenDN,
                x.MaST,
                x.MaVaiTro,
                x.TrangThai
            }).ToListAsync(ct));
        // 7.4. VAITRO
        var vaiTro = nhanVien
            .Select(x => x.MaVaiTro)
            .Distinct();
        Luu("VAITRO", await db.VaiTros.AsNoTracking()
            .Where(x => vaiTro.Contains(x.MaVaiTro))
            .OrderBy(x => x.MaVaiTro)
            .Select(x => new
            {
                x.MaVaiTro,
                x.TenVaiTro
            }).ToListAsync(ct));
        // 7.5. PHANQUYEN
        var quyen = db.PhanQuyens.AsNoTracking()
            .Where(x =>
                x.NenTang == "POS" ||
                x.MaPQ == "POS");
        Luu("PHANQUYEN", await quyen
            .OrderBy(x => x.MaPQ)
            .Select(x => new
            {
                x.MaPQ,
                x.TenPQ,
                x.NenTang,
                x.QuyenCha
            }).ToListAsync(ct));
        // 7.6. VAITRO_PHANQUYEN
        Luu("VAITRO_PHANQUYEN",
            await db.VaiTroPhanQuyens.AsNoTracking()
            .Where(x =>
                vaiTro.Contains(x.MaVaiTro) &&
                quyen.Any(q => q.MaPQ == x.MaPQ))
            .OrderBy(x => x.MaVaiTro)
            .ThenBy(x => x.MaPQ)
            .Select(x => new
            {
                x.MaVaiTro,
                x.MaPQ
            }).ToListAsync(ct));
        // 7.7. DANHMUC
        Luu("DANHMUC", await db.DanhMucs.AsNoTracking()
            .OrderBy(x => x.MaDM)
            .Select(x => new
            {
                x.MaDM,
                x.TenDanhMuc
            }).ToListAsync(ct));
        // 7.8. THUE
        Luu("THUE", await db.Thues.AsNoTracking()
            .OrderBy(x => x.MaThue)
            .Select(x => new
            {
                x.MaThue,
                x.TenThue,
                x.ThueSuat,
                x.TrangThai
            }).ToListAsync(ct));
        // 7.9. SANPHAM
        var tonKho = db.SanPhamTonKhos.AsNoTracking()
            .Where(x =>
                x.MaST == maST &&
                x.TrangThaiKinhDoanh == 1);
        var sanPham = db.SanPhams.AsNoTracking()
            .Where(x =>
                tonKho.Any(t => t.MaSP == x.MaSP));
        Luu("SANPHAM", await sanPham
            .OrderBy(x => x.MaSP)
            .Select(x => new
            {
                x.MaSP,
                x.UPC,
                x.TenSP,
                x.DonViTinh,
                x.LoaiSP,
                x.MaDM,
                x.MaThue
            }).ToListAsync(ct));
        // 7.10. SANPHAMTONKHO
        Luu("SANPHAMTONKHO", await tonKho
            .OrderBy(x => x.MaST)
            .ThenBy(x => x.MaSP)
            .Select(x => new
            {
                x.MaST,
                x.MaSP,
                x.GiaBan,
                x.SoLuongTon,
                x.TrangThaiKinhDoanh
            }).ToListAsync(ct));
        // 7.11. PTTHANHTOAN
        Luu("PTTHANHTOAN", await db.PTThanhToans.AsNoTracking()
            .Where(x => x.TrangThai == 1)
            .OrderBy(x => x.MaPTTT)
            .Select(x => new
            {
                x.MaPTTT,
                x.TenPTTT,
                x.TrangThai
            }).ToListAsync(ct));
        // 7.12. KHACHHANG
        Luu("KHACHHANG", await db.KhachHangs.AsNoTracking()
            .OrderBy(x => x.MaKH)
            .Select(x => new
            {
                x.MaKH,
                x.TenKH,
                x.SoDT,
                x.Email,
                x.DiaChi,
                x.DiemTichLuy,
                x.DiemSuDung,
                x.DiemKhaDung
            }).ToListAsync(ct));
        // 7.13. CABANHANG
        // Chỉ tải ca đang mở của POS hiện tại.
        var caBanHang = db.CaBanHangs.AsNoTracking()
            .Where(x =>
                x.MaST == maST &&
                x.MaPOS == maPOS &&
                x.TrangThai == 1);
        var danhSachCa = await caBanHang.OrderBy(x => x.MaCa).ToListAsync(ct);
        var danhSachTienDauCa = await db.TienDauCas.AsNoTracking()
            .Where(x => caBanHang.Any(c => c.MaCa == x.MaCa))
            .OrderBy(x => x.MaCa).ThenBy(x => x.ThoiGian).ThenBy(x => x.MaTDC)
            .ToListAsync(ct);
        foreach (var ca in danhSachCa)
        {
            var tien = danhSachTienDauCa.Where(x => x.MaCa == ca.MaCa && x.Loai == 0).ToList();
            if (tien.Count != 1 || tien[0].MaTDC != ca.MaCa + "-DC-001" ||
                tien[0].SoTien < 0m || tien[0].MaNVCapTien != ca.MaNV || tien[0].MaNVNhanTien != ca.MaNV)
                throw new InvalidOperationException($"Dữ liệu tiền đầu ca của ca {ca.MaCa} không hợp lệ!");
        }
        Luu("CABANHANG", danhSachCa.Select(x => new
        {
            x.MaCa,
            ThoiGianMo = ChuyenThoiGian(x.ThoiGianMo),
            ThoiGianDong = ChuyenThoiGianNullable(x.ThoiGianDong),
            x.TienCuoiCa,
            x.TongTienBan,
            x.TrangThai,
            x.MaNV,
            x.MaST,
            x.MaPOS
        }).ToList());
        // 7.14. TIENDAUCA - Đồng bộ cả giao dịch đã hủy và còn hiệu lực.
        Luu("TIENDAUCA", danhSachTienDauCa.Select(x => new
        {
            x.MaTDC,
            x.MaCa,
            x.Loai,
            x.SoTien,
            x.MaNVCapTien,
            x.MaNVNhanTien,
            ThoiGian = ChuyenThoiGian(x.ThoiGian),
            x.GhiChu,
            x.TrangThai,
            x.MaNVHuy,
            ThoiGianHuy = ChuyenThoiGianNullable(x.ThoiGianHuy),
            x.LyDoHuy
        }).ToList());
        // 7.15. HOADON
        // Chỉ tải hóa đơn thuộc ca đang mở.
        var hoaDon = db.HoaDons.AsNoTracking()
            .Where(x =>
                caBanHang.Any(c => c.MaCa == x.MaCa));
        var danhSachHoaDon = await hoaDon
            .OrderBy(x => x.MaHD)
            .ToListAsync(ct);
        Luu("HOADON", danhSachHoaDon.Select(x => new
        {
            x.MaHD,
            NgayLap = ChuyenThoiGianNullable(x.NgayLap),
            NgayHoanThanh =
                ChuyenThoiGianNullable(x.NgayHoanThanh),
            x.TongTienTruocThue,
            x.TongTienThue,
            TongTienDonHang = x.TongTien,
            x.TongTienThanhToan,
            x.TienThua,
            x.DiaChiGiaoHang,
            x.GhiChu,
            x.TrangThai,
            x.MaKH,
            x.MaCa
        }).ToList());
        // 7.16. CHITIETHOADON
        Luu("CHITIETHOADON",
            await db.ChiTietHoaDons.AsNoTracking()
            .Where(x =>
                hoaDon.Any(h => h.MaHD == x.MaHD))
            .OrderBy(x => x.MaHD)
            .ThenBy(x => x.MaSP)
            .Select(x => new
            {
                x.MaHD,
                x.MaSP,
                SoLuongMua = x.SoLuong,
                DonGiaBan = x.DonGia,
                x.ThueSuat,
                x.TienThue,
                x.ThanhTien,
                x.TrangThai
            }).ToListAsync(ct));
        // 7.17. CHITIETTHANHTOAN
        Luu("CHITIETTHANHTOAN",
            await db.ChiTietThanhToans.AsNoTracking()
            .Where(x =>
                hoaDon.Any(h => h.MaHD == x.MaHD))
            .OrderBy(x => x.MaHD)
            .ThenBy(x => x.MaPTTT)
            .Select(x => new
            {
                x.MaHD,
                x.MaPTTT,
                x.SoTienThanhToan
            }).ToListAsync(ct));
        // 7.18. TRAHANG
        var traHang = db.TraHangs.AsNoTracking()
            .Where(x =>
                caBanHang.Any(c => c.MaCa == x.MaCa));
        var danhSachTraHang = await traHang
            .OrderBy(x => x.MaTH)
            .ToListAsync(ct);
        Luu("TRAHANG", danhSachTraHang.Select(x => new
        {
            x.MaTH,
            NgayTra = ChuyenThoiGianNullable(x.NgayTra),
            x.TongTienTruocThue,
            x.TongTienThue,
            x.TongTienTra,
            x.LyDoTra,
            x.LoaiTraHang,
            x.MaHD,
            x.MaCa,
            x.MaNV
        }).ToList());
        // 7.19. CHITIETTRAHANG
        Luu("CHITIETTRAHANG",
            await db.ChiTietTraHangs.AsNoTracking()
            .Where(x =>
                traHang.Any(t => t.MaTH == x.MaTH))
            .OrderBy(x => x.MaTH)
            .ThenBy(x => x.MaSP)
            .Select(x => new
            {
                x.MaTH,
                x.MaSP,
                x.SoLuongTra,
                x.DonGiaTra,
                x.ThueSuat,
                x.TienThue,
                x.ThanhTienTra,
                x.GhiChu
            }).ToListAsync(ct));
        await giaoDich.CommitAsync(ct);
        return ketQua;
    }
    // 8. Dọn dẹp phiên Full Sync hết hạn
    private static void DonDepPhienHetHan()
    {
        var hienTai = LayThoiGianMayChu();
        foreach (var phien in DanhSachPhien)
        {
            if (phien.Value.ThoiGianHetHan <= hienTai)
            {
                DanhSachPhien.TryRemove(phien.Key, out _);
            }
        }
    }
    // 9. Kiểm tra phiên Full Sync
    private static PhienFullSync LayPhienFullSync(
        Guid maPhienDongBo,
        string maNV,
        string maST,
        string maPOS,
        Guid uuid)
    {
        DonDepPhienHetHan();
        if (!DanhSachPhien.TryGetValue(
                maPhienDongBo,
                out var phien))
        {
            throw new InvalidOperationException(
                "Phiên Full Sync không tồn tại hoặc đã hết hạn!");
        }
        if (phien.MaNV != maNV ||
            phien.MaST != maST ||
            phien.MaPOS != maPOS ||
            phien.UUID != uuid)
        {
            throw new UnauthorizedAccessException(
                "Không có quyền truy cập phiên đồng bộ!");
        }
        return phien;
    }
    // 10. Khởi tạo Full Sync
    public async Task<POSKhoiTaoFullSyncResponse> KhoiTaoFullSyncAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        CancellationToken ct = default)
    {
        DonDepPhienHetHan();
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        // Hủy phiên cũ của cùng thiết bị.
        foreach (var item in DanhSachPhien)
        {
            if (item.Value.UUID == uuid &&
                item.Value.MaST == maST &&
                item.Value.MaPOS == maPOS)
            {
                DanhSachPhien.TryRemove(item.Key, out _);
            }
        }
        // Capture Snapshot và Data Version tại cùng thời điểm.
        var snapshot =
            await TaiDuLieuAsync(maNV, maST, maPOS, uuid, ct);
        var phien = new PhienFullSync
        {
            MaPhienDongBo = Guid.NewGuid(),
            MaNV = maNV,
            MaST = maST,
            MaPOS = maPOS,
            UUID = uuid,
            PhienBanMucTieu = snapshot.ThongTin.PhienBanDuLieu,
            ThoiGianHetHan =
                LayThoiGianMayChu().Add(ThoiHanPhienDongBo),
            ThongTin = snapshot.ThongTin,
            DuLieu = snapshot.DuLieu
        };
        foreach (var tenBang in DanhSachBang)
        {
            phien.ViTriDongBo[tenBang] = 0;
        }
        DanhSachPhien[phien.MaPhienDongBo] = phien;
        return new POSKhoiTaoFullSyncResponse
        {
            ThanhCong = true,
            ThongBao = "Khởi tạo Full Sync thành công.",
            MaPhienDongBo = phien.MaPhienDongBo,
            ThongTin = phien.ThongTin,
            PhienBanMucTieu = phien.PhienBanMucTieu,
            DanhSachBang = [.. DanhSachBang],
            ThoiGianHetHan = phien.ThoiGianHetHan
        };
    }
    // 11. Full Sync phân trang
    public async Task<POSFullSyncResponse> FullSyncAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        POSFullSyncRequest yeuCau,
        CancellationToken ct = default)
    {
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        if (!yeuCau.MaPhienDongBo.HasValue ||
            yeuCau.MaPhienDongBo.Value == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Mã phiên đồng bộ không hợp lệ!");
        }
        var phien = LayPhienFullSync(
            yeuCau.MaPhienDongBo.Value,
            maNV,
            maST,
            maPOS,
            uuid);
        var tenBang =
            yeuCau.TenBang?.Trim().ToUpperInvariant()
            ?? string.Empty;
        if (!DanhSachBang.Contains(tenBang))
        {
            throw new InvalidOperationException(
                "Bảng dữ liệu không được hỗ trợ!");
        }
        if (yeuCau.KichThuocTrang < 1 ||
            yeuCau.KichThuocTrang > KichThuocTrangToiDa)
        {
            throw new InvalidOperationException(
                "Kích thước trang phải từ 1 đến 5000!");
        }
        var viTri = 0;
        if (!string.IsNullOrWhiteSpace(yeuCau.ConTro) &&
            (!int.TryParse(yeuCau.ConTro, out viTri) ||
             viTri < 0))
        {
            throw new InvalidOperationException(
                "Con trỏ đồng bộ không hợp lệ!");
        }
        lock (phien.KhoaDongBo)
        {
            if (!DanhSachPhien.ContainsKey(phien.MaPhienDongBo) ||
                phien.ThoiGianHetHan <= LayThoiGianMayChu())
            {
                throw new InvalidOperationException(
                    "Phiên đồng bộ đã hết hiệu lực!");
            }
            if (!phien.DuLieu.TryGetValue(
                    tenBang,
                    out var duLieuBang))
            {
                throw new InvalidOperationException(
                    "Không tìm thấy dữ liệu trong Snapshot!");
            }
            var tongSoBanGhi = duLieuBang.GetArrayLength();
            var viTriDaDongBo = phien.ViTriDongBo[tenBang];
            // Không cho phép bỏ qua dữ liệu chưa tải.
            // Cho phép tải lại trang cũ khi mất kết nối.
            if (viTri > viTriDaDongBo ||
                viTri > tongSoBanGhi)
            {
                throw new InvalidOperationException(
                    "Vị trí đồng bộ không hợp lệ!");
            }
            var soLuong = Math.Min(
                yeuCau.KichThuocTrang,
                tongSoBanGhi - viTri);
            var danhSach = new List<JsonElement>(soLuong);
            for (var i = viTri; i < viTri + soLuong; i++)
            {
                danhSach.Add(duLieuBang[i]);
            }
            var viTriTiepTheo = viTri + soLuong;
            var conDuLieu = viTriTiepTheo < tongSoBanGhi;
            phien.ViTriDongBo[tenBang] =
                Math.Max(viTriDaDongBo, viTriTiepTheo);
            if (!conDuLieu)
            {
                phien.BangDaHoanThanh.Add(tenBang);
            }
            return new POSFullSyncResponse
            {
                ThanhCong = true,
                ThongBao = "Tải dữ liệu thành công.",
                MaPhienDongBo = phien.MaPhienDongBo,
                ThongTin = phien.ThongTin,
                PhienBanMucTieu = phien.PhienBanMucTieu,
                TenBang = tenBang,
                SoLuongBanGhi = danhSach.Count,
                ConDuLieu = conDuLieu,
                ConTroTiepTheo = conDuLieu
                    ? viTriTiepTheo.ToString()
                    : null,
                DuLieu = danhSach
            };
        }
    }
    // 12. Hoàn thành Full Sync
    public async Task<POSHoanThanhFullSyncResponse>
        HoanThanhFullSyncAsync(
            string maNV,
            string maST,
            string maPOS,
            Guid uuid,
            POSHoanThanhFullSyncRequest yeuCau,
            CancellationToken ct = default)
    {
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        var phien = LayPhienFullSync(
            yeuCau.MaPhienDongBo,
            maNV,
            maST,
            maPOS,
            uuid);
        var thongTinHienTai =
            await LayThongTinDongBoAsync(maST, maPOS, uuid, ct);
        lock (phien.KhoaDongBo)
        {
            if (!DanhSachPhien.ContainsKey(phien.MaPhienDongBo) ||
                phien.ThoiGianHetHan <= LayThoiGianMayChu())
            {
                throw new InvalidOperationException(
                    "Phiên đồng bộ đã hết hiệu lực!");
            }
            if (yeuCau.PhienBanMucTieu != phien.PhienBanMucTieu)
            {
                throw new InvalidOperationException(
                    "Phiên bản Snapshot không hợp lệ!");
            }
            if (phien.PhienBanMucTieu <
                    thongTinHienTai.PhienBanToiThieu ||
                phien.PhienBanMucTieu >
                    thongTinHienTai.PhienBanDuLieu)
            {
                DanhSachPhien.TryRemove(
                    phien.MaPhienDongBo,
                    out _);
                throw new InvalidOperationException(
                    "Snapshot không còn hợp lệ. " +
                    "Vui lòng thực hiện Full Sync lại!");
            }
            if (!DanhSachBang.All(
                    x => phien.BangDaHoanThanh.Contains(x)))
            {
                return new POSHoanThanhFullSyncResponse
                {
                    ThanhCong = false,
                    MaLoi = "CHUADONGBOHOANTAT",
                    ThongBao =
                        "Chưa tải đầy đủ dữ liệu của 19 bảng.",
                    ThongTin = phien.ThongTin,
                    PhienBanDaDongBo = 0,
                    CanDeltaSync = false
                };
            }
            var ketQua = new POSHoanThanhFullSyncResponse
            {
                ThanhCong = true,
                ThongBao = "Full Sync thành công.",
                ThongTin = phien.ThongTin,
                PhienBanDaDongBo = phien.PhienBanMucTieu,
                CanDeltaSync =
                    thongTinHienTai.PhienBanDuLieu >
                    phien.PhienBanMucTieu
            };
            // Không tự động Delta Sync sau Full Sync.
            DanhSachPhien.TryRemove(
                phien.MaPhienDongBo,
                out _);
            return ketQua;
        }
    }
    // 13. Hủy Full Sync
    public async Task<bool> HuyFullSyncAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        Guid maPhienDongBo,
        CancellationToken ct = default)
    {
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        var phien = LayPhienFullSync(
            maPhienDongBo,
            maNV,
            maST,
            maPOS,
            uuid);
        lock (phien.KhoaDongBo)
        {
            return DanhSachPhien.TryRemove(
                maPhienDongBo,
                out _);
        }
    }
    // 14. Hàm hỗ trợ xử lý Delta Sync
    // 14.1. Đọc dữ liệu JSON
    private static JsonElement? DocJson(string? duLieu)
    {
        if (string.IsNullOrWhiteSpace(duLieu))
        {
            return null;
        }
        using var json = JsonDocument.Parse(duLieu);
        return json.RootElement.Clone();
    }
    // 14.2. Lấy giá trị chuỗi
    private static string? LayChuoi(
        JsonElement? duLieu,
        string tenCot)
    {
        if (!duLieu.HasValue ||
            duLieu.Value.ValueKind != JsonValueKind.Object ||
            !duLieu.Value.TryGetProperty(
                tenCot,
                out var giaTri) ||
            giaTri.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        return giaTri.ToString();
    }
    // 14.3. Lấy giá trị số nguyên
    private static int LaySoNguyen(
        JsonElement? duLieu,
        string tenCot)
    {
        if (!duLieu.HasValue ||
            duLieu.Value.ValueKind != JsonValueKind.Object ||
            !duLieu.Value.TryGetProperty(
                tenCot,
                out var giaTri))
        {
            return 0;
        }
        return giaTri.ValueKind == JsonValueKind.Number &&
               giaTri.TryGetInt32(out var ketQua)
            ? ketQua
            : 0;
    }
    // 15. Delta Sync phân trang
    public async Task<POSDeltaSyncResponse> DeltaSyncAsync(
        string maNV,
        string maST,
        string maPOS,
        Guid uuid,
        POSDeltaSyncRequest yeuCau,
        CancellationToken ct = default)
    {
        await using var giaoDich =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                ct);
        await KiemTraThietBiAsync(maNV, maST, maPOS, uuid, ct);
        var thongTin =
            await LayThongTinDongBoAsync(maST, maPOS, uuid, ct);
        var ketQua = new POSDeltaSyncResponse
        {
            ThanhCong = true,
            ThongTin = thongTin,
            PhienBanBatDau = yeuCau.PhienBanHienTai,
            PhienBanTiepTheo = yeuCau.PhienBanHienTai,
            PhienBanMucTieu =
                yeuCau.PhienBanMucTieu ??
                thongTin.PhienBanDuLieu
        };
        POSDeltaSyncResponse YeuCauFullSync(string thongBao)
        {
            ketQua.ThanhCong = false;
            ketQua.CanDongBoToanBo = true;
            ketQua.MaLoi = "CANFULLSYNC";
            ketQua.ThongBao = thongBao;
            ketQua.ConDuLieu = false;
            ketQua.SoLuongThayDoi = 0;
            ketQua.PhienBanTiepTheo = yeuCau.PhienBanHienTai;
            ketQua.DanhSachThayDoi.Clear();
            return ketQua;
        }
        // 15.1. Kiểm tra kích thước trang
        if (yeuCau.KichThuocTrang < 1 ||
            yeuCau.KichThuocTrang > KichThuocDeltaToiDa)
        {
            ketQua.ThanhCong = false;
            ketQua.MaLoi = "KICHTHUOCTRANGKHONGHOPLE";
            ketQua.ThongBao =
                "Kích thước trang phải từ 1 đến 1000.";
            return ketQua;
        }
        // 15.2. Kiểm tra phiên bản dữ liệu
        if (yeuCau.PhienBanHienTai < 0 ||
            yeuCau.PhienBanHienTai < thongTin.PhienBanToiThieu ||
            yeuCau.PhienBanHienTai > thongTin.PhienBanDuLieu ||
            ketQua.PhienBanMucTieu > thongTin.PhienBanDuLieu ||
            ketQua.PhienBanMucTieu < yeuCau.PhienBanHienTai)
        {
            return YeuCauFullSync(
                "Phiên bản dữ liệu không hợp lệ.");
        }
        // 15.3. Không có dữ liệu mới
        if (yeuCau.PhienBanHienTai == ketQua.PhienBanMucTieu)
        {
            ketQua.ThongBao = "Dữ liệu đã được cập nhật.";
            await giaoDich.CommitAsync(ct);
            return ketQua;
        }
        // 15.4. Đọc nhật ký theo thứ tự phiên bản
        var nhatKy = await db.POSNhatKyThayDoiDuLieus
            .AsNoTracking()
            .Where(x =>
                x.PhienBan > yeuCau.PhienBanHienTai &&
                x.PhienBan <= ketQua.PhienBanMucTieu)
            .OrderBy(x => x.PhienBan)
            .Take(yeuCau.KichThuocTrang + 1)
            .ToListAsync(ct);
        if (nhatKy.Count == 0)
        {
            return YeuCauFullSync(
                "Không tìm thấy nhật ký thay đổi.");
        }
        // 15.5. Kiểm tra tính liên tục của nhật ký
        var phienBanDuKien = yeuCau.PhienBanHienTai;
        foreach (var item in nhatKy)
        {
            if (item.PhienBan != ++phienBanDuKien)
            {
                return YeuCauFullSync(
                    "Nhật ký thay đổi không đầy đủ.");
            }
        }
        ketQua.ConDuLieu =
            nhatKy.Count > yeuCau.KichThuocTrang;
        if (ketQua.ConDuLieu)
        {
            nhatKy.RemoveAt(nhatKy.Count - 1);
        }
        // 15.6. Xử lý từng bản ghi thay đổi
        foreach (var item in nhatKy)
        {
            if (!DanhSachBang.Contains(item.TenBang))
            {
                return YeuCauFullSync(
                    "Bảng dữ liệu không được hỗ trợ.");
            }
            if (item.LoaiThayDoi != POSLoaiThayDoi.Them &&
                item.LoaiThayDoi != POSLoaiThayDoi.CapNhat &&
                item.LoaiThayDoi != POSLoaiThayDoi.Xoa)
            {
                return YeuCauFullSync(
                    "Loại thay đổi không hợp lệ.");
            }
            if ((item.LoaiThayDoi != POSLoaiThayDoi.Xoa &&
                 item.DuLieu == null) ||
                (item.LoaiThayDoi != POSLoaiThayDoi.Them &&
                 item.DuLieuCu == null))
            {
                return YeuCauFullSync(
                    "Nhật ký thiếu nội dung dữ liệu.");
            }
            JsonElement? khoaChinh;
            JsonElement? duLieuMoi;
            JsonElement? duLieuCu;
            try
            {
                khoaChinh = DocJson(item.KhoaChinh);
                duLieuMoi = DocJson(item.DuLieu);
                duLieuCu = DocJson(item.DuLieuCu);
            }
            catch (JsonException)
            {
                return YeuCauFullSync(
                    "Dữ liệu nhật ký không hợp lệ.");
            }
            if (!khoaChinh.HasValue ||
                khoaChinh.Value.ValueKind != JsonValueKind.Object)
            {
                return YeuCauFullSync(
                    "Khóa chính không hợp lệ.");
            }
            if ((duLieuMoi.HasValue &&
                 duLieuMoi.Value.ValueKind != JsonValueKind.Object) ||
                (duLieuCu.HasValue &&
                 duLieuCu.Value.ValueKind != JsonValueKind.Object))
            {
                return YeuCauFullSync(
                    "Nội dung bản ghi không hợp lệ.");
            }
            var thuocPhamViCu = false;
            var thuocPhamViMoi = false;
            // 15.7. Xác định phạm vi dữ liệu của POS
            switch (item.TenBang)
            {
                // Dữ liệu dùng chung.
                case "DANHMUC":
                case "THUE":
                case "KHACHHANG":
                    thuocPhamViCu = duLieuCu.HasValue;
                    thuocPhamViMoi = duLieuMoi.HasValue;
                    break;
                // Chỉ đồng bộ phương thức thanh toán đang hoạt động.
                case "PTTHANHTOAN":
                    thuocPhamViCu =
                        duLieuCu.HasValue &&
                        LaySoNguyen(duLieuCu, "TrangThai") == 1;
                    thuocPhamViMoi =
                        duLieuMoi.HasValue &&
                        LaySoNguyen(duLieuMoi, "TrangThai") == 1;
                    break;
                // Chỉ đồng bộ siêu thị hiện tại.
                case "SIEUTHI":
                    thuocPhamViCu =
                        duLieuCu.HasValue &&
                        LayChuoi(duLieuCu, "MaST") == maST &&
                        LaySoNguyen(duLieuCu, "TrangThai") == 1;
                    thuocPhamViMoi =
                        duLieuMoi.HasValue &&
                        LayChuoi(duLieuMoi, "MaST") == maST &&
                        LaySoNguyen(duLieuMoi, "TrangThai") == 1;
                    break;
                // Chỉ đồng bộ thiết bị POS hiện tại.
                case "POS":
                    thuocPhamViCu =
                        duLieuCu.HasValue &&
                        LayChuoi(duLieuCu, "MaST") == maST &&
                        LayChuoi(duLieuCu, "MaPOS") == maPOS &&
                        Guid.TryParse(
                            LayChuoi(duLieuCu, "UUID"),
                            out var uuidCu) &&
                        uuidCu == uuid &&
                        LaySoNguyen(
                            duLieuCu,
                            "TrangThaiSuDung") == 1;
                    thuocPhamViMoi =
                        duLieuMoi.HasValue &&
                        LayChuoi(duLieuMoi, "MaST") == maST &&
                        LayChuoi(duLieuMoi, "MaPOS") == maPOS &&
                        Guid.TryParse(
                            LayChuoi(duLieuMoi, "UUID"),
                            out var uuidMoi) &&
                        uuidMoi == uuid &&
                        LaySoNguyen(
                            duLieuMoi,
                            "TrangThaiSuDung") == 1;
                    break;
                // Tồn kho thuộc siêu thị hiện tại.
                case "SANPHAMTONKHO":
                    thuocPhamViCu =
                        duLieuCu.HasValue &&
                        LayChuoi(duLieuCu, "MaST") == maST &&
                        LaySoNguyen(
                            duLieuCu,
                            "TrangThaiKinhDoanh") == 1;
                    thuocPhamViMoi =
                        duLieuMoi.HasValue &&
                        LayChuoi(duLieuMoi, "MaST") == maST &&
                        LaySoNguyen(
                            duLieuMoi,
                            "TrangThaiKinhDoanh") == 1;
                    // Thêm hoặc loại bỏ tồn kho có thể làm
                    // thay đổi phạm vi của bảng SANPHAM.
                    if (thuocPhamViCu != thuocPhamViMoi)
                    {
                        return YeuCauFullSync(
                            "Phạm vi sản phẩm kinh doanh đã thay đổi.");
                    }
                    break;
                // Sản phẩm phụ thuộc vào tồn kho của siêu thị.
                case "SANPHAM":
                    // Chỉ dùng trạng thái hiện tại để xác định
                    // phạm vi khi phiên bản mục tiêu bằng Snapshot.
                    if (ketQua.PhienBanMucTieu !=
                        thongTin.PhienBanDuLieu)
                    {
                        return YeuCauFullSync(
                            "Phạm vi sản phẩm không thể xác định " +
                            "tại phiên bản mục tiêu.");
                    }
                    var maSP = LayChuoi(khoaChinh, "MaSP");
                    if (string.IsNullOrWhiteSpace(maSP))
                    {
                        return YeuCauFullSync(
                            "Mã sản phẩm không hợp lệ.");
                    }
                    var tonKhoHopLe =
                        await db.SanPhamTonKhos
                        .AsNoTracking()
                        .AnyAsync(x =>
                            x.MaST == maST &&
                            x.MaSP == maSP &&
                            x.TrangThaiKinhDoanh == 1,
                            ct);
                    // DELETE sản phẩm có thể kéo theo xóa tồn kho.
                    if (item.LoaiThayDoi == POSLoaiThayDoi.Xoa)
                    {
                        return YeuCauFullSync(
                            "Có sản phẩm bị xóa.");
                    }
                    // Kiểm tra thay đổi tồn kho trong khoảng
                    // phiên bản của trang đang xử lý.
                    var coThayDoiTonKho =
                        await db.POSNhatKyThayDoiDuLieus
                        .AsNoTracking()
                        .AnyAsync(x =>
                            x.PhienBan >
                                yeuCau.PhienBanHienTai &&
                            x.PhienBan <=
                                ketQua.PhienBanMucTieu &&
                            x.TenBang == "SANPHAMTONKHO" &&
                            (x.MaST == maST ||
                             x.MaSTCu == maST),
                            ct);
                    if (coThayDoiTonKho)
                    {
                        return YeuCauFullSync(
                            "Cần kiểm tra lại phạm vi sản phẩm " +
                            "và tồn kho.");
                    }
                    thuocPhamViCu =
                        duLieuCu.HasValue && tonKhoHopLe;
                    thuocPhamViMoi =
                        duLieuMoi.HasValue && tonKhoHopLe;
                    break;
                // Thay đổi nhân viên có thể ảnh hưởng vai trò,
                // quyền truy cập và xác thực Offline.
                case "NHANVIEN":
                    if (duLieuCu.HasValue &&
                        (LayChuoi(duLieuCu, "MaST") == null ||
                         LayChuoi(duLieuCu, "MaST") == maST))
                    {
                        return YeuCauFullSync(
                            "Thông tin nhân viên hoặc " +
                            "quyền truy cập đã thay đổi.");
                    }
                    if (duLieuMoi.HasValue &&
                        (LayChuoi(duLieuMoi, "MaST") == null ||
                         LayChuoi(duLieuMoi, "MaST") == maST))
                    {
                        return YeuCauFullSync(
                            "Thông tin nhân viên hoặc " +
                            "quyền truy cập đã thay đổi.");
                    }
                    continue;
                // Các bảng phân quyền có quan hệ phụ thuộc.
                case "VAITRO":
                case "PHANQUYEN":
                case "VAITRO_PHANQUYEN":
                    return YeuCauFullSync(
                        "Cấu hình vai trò hoặc phân quyền đã thay đổi.");
                // Chỉ đồng bộ ca đang mở của POS hiện tại.
                case "CABANHANG":
                    thuocPhamViCu =
                        duLieuCu.HasValue &&
                        LayChuoi(duLieuCu, "MaST") == maST &&
                        LayChuoi(duLieuCu, "MaPOS") == maPOS &&
                        LaySoNguyen(duLieuCu, "TrangThai") == 1;
                    thuocPhamViMoi =
                        duLieuMoi.HasValue &&
                        LayChuoi(duLieuMoi, "MaST") == maST &&
                        LayChuoi(duLieuMoi, "MaPOS") == maPOS &&
                        LaySoNguyen(duLieuMoi, "TrangThai") == 1;
                    // Yêu cầu Full Sync khi dữ liệu ca thuộc POS hiện tại thay đổi.
                    // Đảm bảo tiền đầu ca được lấy từ bảng TIENDAUCA.
                    if (thuocPhamViCu || thuocPhamViMoi)
                    {
                        return YeuCauFullSync(
                            "Dữ liệu ca bán hàng đã thay đổi.");
                    }
                    break;
                // Dữ liệu giao dịch phụ thuộc ca bán hàng.
                case "TIENDAUCA":
                case "HOADON":
                case "CHITIETHOADON":
                case "CHITIETTHANHTOAN":
                case "TRAHANG":
                case "CHITIETTRAHANG":
                    // Bỏ qua giao dịch chắc chắn thuộc siêu thị khác.
                    if (item.MaST != maST &&
                        item.MaSTCu != maST &&
                        (item.MaST != null ||
                         item.MaSTCu != null))
                    {
                        continue;
                    }
                    // Không trả dữ liệu giao dịch khi chưa xác định
                    // chính xác phạm vi ca và thiết bị.
                    return YeuCauFullSync(
                        "Dữ liệu giao dịch hoặc phạm vi " +
                        "ca bán hàng đã thay đổi.");
                default:
                    return YeuCauFullSync(
                        "Bảng dữ liệu không được hỗ trợ.");
            }
            // 15.8. Bỏ qua dữ liệu không thuộc phạm vi POS
            if (!thuocPhamViCu && !thuocPhamViMoi)
            {
                continue;
            }
            // 15.9. Xác định thao tác trên IndexedDB
            string loaiThayDoi;
            JsonElement? duLieuDongBo;
            if (thuocPhamViCu && !thuocPhamViMoi)
            {
                // Bản ghi không còn thuộc phạm vi đồng bộ.
                loaiThayDoi = POSLoaiThayDoi.Xoa;
                duLieuDongBo = null;
            }
            else if (!thuocPhamViCu && thuocPhamViMoi)
            {
                // Bản ghi mới thuộc phạm vi đồng bộ.
                loaiThayDoi = POSLoaiThayDoi.Them;
                duLieuDongBo = duLieuMoi;
            }
            else
            {
                // Bản ghi vẫn thuộc phạm vi và được cập nhật.
                loaiThayDoi = POSLoaiThayDoi.CapNhat;
                duLieuDongBo = duLieuMoi;
            }
            // 15.10. Chuẩn hóa thời gian ca bán hàng
            if (item.TenBang == "CABANHANG" &&
                duLieuDongBo.HasValue)
            {
                var noiDung =
                    JsonSerializer.Deserialize<
                        Dictionary<string, JsonElement>>(
                            duLieuDongBo.Value.GetRawText());
                if (noiDung == null)
                {
                    return YeuCauFullSync(
                        "Dữ liệu ca bán hàng không hợp lệ.");
                }
                foreach (var tenCot in new[]
                {
                    "ThoiGianMo",
                    "ThoiGianDong"
                })
                {
                    if (noiDung.TryGetValue(
                            tenCot,
                            out var giaTri) &&
                        giaTri.ValueKind == JsonValueKind.String)
                    {
                        if (!giaTri.TryGetDateTime(
                                out var thoiGian))
                        {
                            return YeuCauFullSync(
                                "Thời gian ca bán hàng không hợp lệ.");
                        }
                        noiDung[tenCot] =
                            JsonSerializer.SerializeToElement(
                                ChuyenThoiGian(thoiGian));
                    }
                }
                duLieuDongBo =
                    JsonSerializer.SerializeToElement(noiDung);
            }
            // 15.11. Thêm kết quả thay đổi
            ketQua.DanhSachThayDoi.Add(
                new POSBanGhiThayDoiDTO
                {
                    PhienBan = item.PhienBan,
                    TenBang = item.TenBang,
                    LoaiThayDoi = loaiThayDoi,
                    KhoaChinh = khoaChinh.Value,
                    DuLieu = duLieuDongBo,
                    ThoiGianThayDoi =
                        ChuyenThoiGian(item.ThoiGianThayDoi)
                });
        }
        // 15.12. Cập nhật vị trí đọc nhật ký
        ketQua.PhienBanTiepTheo = nhatKy[^1].PhienBan;
        if (!ketQua.ConDuLieu &&
            ketQua.PhienBanTiepTheo != ketQua.PhienBanMucTieu)
        {
            return YeuCauFullSync(
                "Nhật ký thay đổi chưa đầy đủ.");
        }
        ketQua.SoLuongThayDoi =
            ketQua.DanhSachThayDoi.Count;
        ketQua.ThongBao =
            "Tải dữ liệu thay đổi thành công.";
        await giaoDich.CommitAsync(ct);
        return ketQua;
    }
    // 16. Kiểm tra điều kiện xóa dữ liệu cục bộ
    // Chỉ kiểm tra và xác thực trên Database.
    // Không xóa hoặc cập nhật dữ liệu trên Database.
    public async Task<(
        bool ChoPhepXoa,
        string MaLoi,
        string ThongBao)> KiemTraXoaCucBoAsync(
            string maNV,
            string maST,
            string maPOS,
            Guid uuid,
            string maSTCu,
            string maPOSCu,
            Guid uuidCu,
            string? tenDN,
            string? matKhau,
            CancellationToken ct = default)
    {
        // 16.1. Kiểm tra UUID của thiết bị
        if (uuidCu != uuid ||
            uuid == Guid.Empty ||
            uuid == Guid.Parse(
                "ffffffff-ffff-ffff-ffff-ffffffffffff"))
        {
            return (
                false,
                "THIETBIKHONGHOPLE",
                "UUID dữ liệu cũ không khớp thiết bị!"
            );
        }
        // 16.2. Kiểm tra thông tin POS cũ
        if (string.IsNullOrWhiteSpace(maSTCu) ||
            string.IsNullOrWhiteSpace(maPOSCu))
        {
            return (
                false,
                "POSCUKHONGHOPLE",
                "Thông tin POS cũ không hợp lệ!"
            );
        }
        // 16.3. Không cho phép xóa dữ liệu của POS hiện tại
        if (string.Equals(
                maST,
                maSTCu,
                StringComparison.OrdinalIgnoreCase) &&
            string.Equals(
                maPOS,
                maPOSCu,
                StringComparison.OrdinalIgnoreCase))
        {
            return (
                false,
                "CUNGPOS",
                "Dữ liệu thuộc POS hiện tại!"
            );
        }
        // 16.4. Kiểm tra thông tin tài khoản xác nhận
        if (string.IsNullOrWhiteSpace(tenDN) ||
            string.IsNullOrWhiteSpace(matKhau))
        {
            return (
                false,
                "THIEUTHONGTINXACTHUC",
                "Vui lòng nhập tên đăng nhập và mật khẩu!"
            );
        }
        tenDN = tenDN.Trim();
        if (tenDN.Length > 256 ||
            matKhau.Length > 1024)
        {
            return (
                false,
                "THONGTINXACTHUCKHONGHOPLE",
                "Thông tin tài khoản không hợp lệ!"
            );
        }
        // 16.5. Khởi tạo transaction đọc nhất quán
        await using var giaoDich =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                ct);
        // 16.6. Kiểm tra phiên đăng nhập và POS hiện tại
        await KiemTraThietBiAsync(
            maNV,
            maST,
            maPOS,
            uuid,
            ct);
        // 16.7. Tìm tài khoản thực hiện xác nhận
        // Tài khoản xác nhận có thể khác tài khoản
        // đang đăng nhập trên POS hiện tại.
        var taiKhoanXacNhan = await db.NhanViens
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.TenDN == tenDN,
                ct);
        if (taiKhoanXacNhan == null ||
            string.IsNullOrWhiteSpace(taiKhoanXacNhan.MatKhau))
        {
            return (
                false,
                "SAITHONGTINXACTHUC",
                "Tên đăng nhập hoặc mật khẩu không chính xác!"
            );
        }
        // 16.8. Xác thực mật khẩu
        // Không sử dụng dữ liệu xác thực Offline.
        // Không lưu hoặc trả mật khẩu về phía Client.
        var passwordHasher = new PasswordHasher<NhanVien>();
        PasswordVerificationResult ketQuaXacThuc;
        try
        {
            ketQuaXacThuc =
                passwordHasher.VerifyHashedPassword(
                    taiKhoanXacNhan,
                    taiKhoanXacNhan.MatKhau,
                    matKhau);
        }
        catch (FormatException)
        {
            return (
                false,
                "SAITHONGTINXACTHUC",
                "Tên đăng nhập hoặc mật khẩu không chính xác!"
            );
        }
        if (ketQuaXacThuc == PasswordVerificationResult.Failed)
        {
            return (
                false,
                "SAITHONGTINXACTHUC",
                "Tên đăng nhập hoặc mật khẩu không chính xác!"
            );
        }
        // 16.9. Kiểm tra trạng thái tài khoản
        if (taiKhoanXacNhan.TrangThai != 1)
        {
            return (
                false,
                "TAIKHOANKHONGHOATDONG",
                "Tài khoản không hoạt động!"
            );
        }
        // 16.10. Kiểm tra phạm vi quản lý POS cũ
        // MaST = null: tài khoản có phạm vi toàn hệ thống.
        // MaST != null: chỉ được quản lý siêu thị tương ứng.
        if (taiKhoanXacNhan.MaST != null &&
            !string.Equals(
                taiKhoanXacNhan.MaST,
                maSTCu,
                StringComparison.OrdinalIgnoreCase))
        {
            return (
                false,
                "KHONGTHUOCPHAMVI",
                "Tài khoản không có quyền quản lý POS cũ!"
            );
        }
        // 16.11. Kiểm tra quyền xóa dữ liệu cục bộ
        // Bắt buộc tài khoản xác nhận có quyền:
        // POS_DL_XOADULIEUCUCBO
        var coQuyenXoa = await db.VaiTroPhanQuyens
            .AsNoTracking()
            .AnyAsync(
                x => x.MaVaiTro == taiKhoanXacNhan.MaVaiTro &&
                     x.MaPQ == QuyenXoaDuLieuCucBo,
                ct);
        if (!coQuyenXoa)
        {
            return (
                false,
                "KHONGCOQUYENXOADULIEUCUCBO",
                "Tài khoản không có quyền xóa dữ liệu cục bộ!"
            );
        }
        // 16.12. Kiểm tra quyền truy cập nền tảng POS
        var coQuyenPOS = await db.VaiTroPhanQuyens
            .AsNoTracking()
            .AnyAsync(
                x => x.MaVaiTro == taiKhoanXacNhan.MaVaiTro &&
                     x.MaPQ == "POS",
                ct);
        if (!coQuyenPOS)
        {
            return (
                false,
                "KHONGCOQUYENPOS",
                "Tài khoản không có quyền truy cập POS!"
            );
        }
        // 16.13. Kiểm tra POS cũ trên Database
        var posCu = await db.POS
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.MaST == maSTCu &&
                     x.MaPOS == maPOSCu,
                ct);
        if (posCu == null)
        {
            return (
                false,
                "POSCUKHONGTONTAI",
                "Không tìm thấy thông tin POS cũ!"
            );
        }
        // 16.14. POS cũ phải được giải phóng
        // UUID phải bằng null.
        // Trạng thái sử dụng phải bằng 0.
        if (posCu.UUID != null ||
            posCu.TrangThai != 0)
        {
            return (
                false,
                "POSCUCHUAGIAIPHONG",
                "Không xác minh được POS cũ đang ở trạng thái đã giải phóng!"
            );
        }
        // 16.15. Kiểm tra ca bán hàng đang mở
        var conCaDangMo = await db.CaBanHangs
            .AsNoTracking()
            .AnyAsync(
                x => x.MaST == maSTCu &&
                     x.MaPOS == maPOSCu &&
                     x.TrangThai == 1,
                ct);
        if (conCaDangMo)
        {
            return (
                false,
                "POSCUCONCAMO",
                "POS cũ vẫn còn ca bán hàng đang mở!"
            );
        }
        // 16.16. Hoàn thành xác thực phía máy chủ
        await giaoDich.CommitAsync(ct);
        // Lưu ý:
        // - Không thay đổi phiên đăng nhập hiện tại.
        // - Không lưu thông tin tài khoản xác nhận.
        // - Không xóa hoặc cập nhật dữ liệu trên Database.
        // - Hàng đợi giao dịch Offline phải được kiểm tra
        //   tại thiết bị POS trước khi thực hiện xóa.
        // - Chỉ trả về kết quả cho phép xóa dữ liệu cục bộ.
        return (
            true,
            "OK",
            "Xác thực thành công. Cho phép xóa dữ liệu cục bộ."
        );
    }
}
