using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Data;
using MiniMart.Web.DTOs;
using MiniMart.Web.Services;
using Npgsql;

namespace MiniMart.Web.Controllers.Api;

[ApiController]
[Route("api/pos/dongbo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class POSDongBoController(
    POSDongBoService dichVu,
    MiniMartDbContext db,
    ILogger<POSDongBoController> logger) : ControllerBase
{
    // 1. Thông tin định danh phiên đăng nhập POS
    private sealed record ThongTinPOS(
        string MaNV,
        string MaST,
        string MaPOS,
        Guid UUID
    );

    // 2. Kiểm tra phiên đăng nhập và thiết bị POS
    private IActionResult? KiemTraPhienDangNhap(
        out ThongTinPOS thongTin)
    {
        thongTin = null!;

        var session = HttpContext.Session;

        var maNV = session.GetString("POS.MaNV");
        var maST = session.GetString("POS.MaST");
        var maPOS = session.GetString("POS.MaPOS");

        if (string.IsNullOrWhiteSpace(maNV) ||
            string.IsNullOrWhiteSpace(maST) ||
            string.IsNullOrWhiteSpace(maPOS) ||
            !Guid.TryParse(
                session.GetString("POS.UUID"),
                out var uuid) ||
            uuid == Guid.Empty)
        {
            return Unauthorized(new
            {
                thanhCong = false,
                maLoi = "PHIENKHONGHOPLE",
                thongBao = "Phiên đăng nhập POS không hợp lệ. Vui lòng đăng nhập lại!"
            });
        }

        // UUID chỉ dùng để đối chiếu thiết bị.
        // Không sử dụng UUID thay thế xác thực Session.
        if (!Guid.TryParse(
                Request.Headers["X-POS-UUID"].ToString(),
                out var uuidYeuCau) ||
            uuidYeuCau != uuid)
        {
            return StatusCode(403, new
            {
                thanhCong = false,
                maLoi = "THIETBIKHONGHOPLE",
                thongBao = "Thiết bị POS không hợp lệ!"
            });
        }

        thongTin = new ThongTinPOS(
            maNV,
            maST,
            maPOS,
            uuid
        );

        return null;
    }

    // 3. Xử lý chung các yêu cầu đồng bộ
    private async Task<IActionResult> XuLyYeuCauAsync(
        Func<ThongTinPOS, Task<IActionResult>> xuLy,
        CancellationToken ct)
    {
        var loi = KiemTraPhienDangNhap(out var thongTin);

        if (loi != null)
        {
            return loi;
        }

        try
        {
            return await xuLy(thongTin);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(403, new
            {
                thanhCong = false,
                maLoi = "KHONGCOQUYEN",
                thongBao = "Tài khoản hoặc cấu hình POS không còn hợp lệ!"
            });
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(
                ex,
                "Yêu cầu đồng bộ POS không hợp lệ."
            );

            return Conflict(new
            {
                thanhCong = false,
                maLoi = "DONGBOKHONGHOPLE",
                thongBao = "Phiên hoặc trạng thái đồng bộ không hợp lệ. Vui lòng kiểm tra lại!"
            });
        }
        catch (Exception ex)
            when (ex is NpgsqlException || ex is TimeoutException)
        {
            logger.LogError(
                ex,
                "Không thể kết nối Database khi đồng bộ POS."
            );

            return StatusCode(503, new
            {
                thanhCong = false,
                maLoi = "LOIDONGBO",
                thongBao = "Không thể tải dữ liệu. Vui lòng thử lại!"
            });
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Lỗi xử lý yêu cầu đồng bộ POS."
            );

            return StatusCode(500, new
            {
                thanhCong = false,
                maLoi = "LOIHETHONG",
                thongBao = "Hệ thống xảy ra lỗi khi đồng bộ dữ liệu!"
            });
        }
    }

    // 4. Kiểm tra kết nối Web Server và Database
    // GET: /api/pos/dongbo/trangthai
    [HttpGet("trangthai")]
    public async Task<IActionResult> TrangThai(
        CancellationToken ct)
    {
        try
        {
            if (!await db.Database.CanConnectAsync(ct))
            {
                return StatusCode(503, new
                {
                    thanhCong = false,
                    maLoi = "MATKETNOIDB",
                    thongBao = "Không thể kết nối Database!"
                });
            }

            return Ok(new
            {
                thanhCong = true,
                thoiGianMayChu = DateTimeOffset.UtcNow
                    .ToOffset(TimeSpan.FromHours(7))
            });
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Không thể kiểm tra kết nối Database."
            );

            return StatusCode(503, new
            {
                thanhCong = false,
                maLoi = "MATKETNOIDB",
                thongBao = "Không thể kết nối Database!"
            });
        }
    }

    // 5. Kiểm tra phiên bản dữ liệu
    // POST: /api/pos/dongbo/kiemtraphienban
    [HttpPost("kiemtraphienban")]
    public Task<IActionResult> KiemTraPhienBan(
        [FromBody] POSKiemTraPhienBanRequest yeuCau,
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.KiemTraPhienBanAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                yeuCau,
                ct
            );

            return Ok(ketQua);

        }, ct);
    }

    // 6. Khởi tạo phiên Full Sync và Capture Snapshot
    // POST: /api/pos/dongbo/full/khoitao
    [HttpPost("full/khoitao")]
    public Task<IActionResult> KhoiTaoFullSync(
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.KhoiTaoFullSyncAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                ct
            );

            return Ok(ketQua);

        }, ct);
    }

    // 7. Tải dữ liệu Full Sync theo từng bảng và từng trang
    // POST: /api/pos/dongbo/full/dulieu
    [HttpPost("full/dulieu")]
    public Task<IActionResult> FullSync(
        [FromBody] POSFullSyncRequest yeuCau,
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.FullSyncAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                yeuCau,
                ct
            );

            return Ok(ketQua);

        }, ct);
    }

    // 8. Hoàn thành Full Sync
    // POST: /api/pos/dongbo/full/hoanthanh
    [HttpPost("full/hoanthanh")]
    public Task<IActionResult> HoanThanhFullSync(
        [FromBody] POSHoanThanhFullSyncRequest yeuCau,
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.HoanThanhFullSyncAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                yeuCau,
                ct
            );

            if (!ketQua.ThanhCong)
            {
                return Conflict(ketQua);
            }

            return Ok(ketQua);

        }, ct);
    }

    // 9. Hủy phiên Full Sync
    // DELETE: /api/pos/dongbo/full/huy/{maPhienDongBo}
    [HttpDelete("full/huy/{maPhienDongBo:guid}")]
    public Task<IActionResult> HuyFullSync(
        Guid maPhienDongBo,
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.HuyFullSyncAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                maPhienDongBo,
                ct
            );

            if (!ketQua)
            {
                return Conflict(new
                {
                    thanhCong = false,
                    maLoi = "PHIENDONGBOKHONGTONTAI",
                    thongBao = "Phiên đồng bộ không tồn tại hoặc đã hết hạn!"
                });
            }

            return Ok(new
            {
                thanhCong = true,
                thongBao = "Đã hủy phiên Full Sync."
            });

        }, ct);
    }

    // 10. Delta Sync theo phiên bản dữ liệu
    // POST: /api/pos/dongbo/delta
    [HttpPost("delta")]
    public Task<IActionResult> DeltaSync(
        [FromBody] POSDeltaSyncRequest yeuCau,
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.DeltaSyncAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                yeuCau,
                ct
            );

            // Client chuyển sang Full Sync khi cần thiết.
            if (ketQua.CanDongBoToanBo)
            {
                return Conflict(ketQua);
            }

            if (!ketQua.ThanhCong)
            {
                return BadRequest(ketQua);
            }

            return Ok(ketQua);

        }, ct);
    }

    // 11. API cũ - duy trì tương thích với DongBo.js hiện tại
    // GET: /api/pos/dongbo/dulieu
    [HttpGet("dulieu")]
    public Task<IActionResult> TaiDuLieu(
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            var ketQua = await dichVu.TaiDuLieuAsync(
                pos.MaNV,
                pos.MaST,
                pos.MaPOS,
                pos.UUID,
                ct
            );

            return Ok(ketQua);

        }, ct);
    }

    // 12. Kiểm tra điều kiện và quyền xóa dữ liệu cục bộ

    // 12.1. DTO yêu cầu xác thực xóa dữ liệu cục bộ
    // Tài khoản xác nhận có thể khác tài khoản đang đăng nhập.
    public sealed record POSKiemTraXoaCucBoRequest(
        string MaSTCu,
        string MaPOSCu,
        Guid UUIDCu,
        string? TenDN,
        string? MatKhau
    );

    // 12.2. API kiểm tra điều kiện và quyền xóa dữ liệu cục bộ
    // POST: /api/pos/dongbo/kiemtraxoacucbo
    [HttpPost("kiemtraxoacucbo")]
    public Task<IActionResult> KiemTraXoaCucBo(
        [FromBody] POSKiemTraXoaCucBoRequest yeuCau,
        CancellationToken ct)
    {
        return XuLyYeuCauAsync(async pos =>
        {
            // 12.3. Bắt buộc sử dụng kết nối HTTPS
            if (!Request.IsHttps)
            {
                return StatusCode(403, new
                {
                    thanhCong = false,
                    choPhepXoa = false,
                    maLoi = "HTTPS_REQUIRED",
                    thongBao = "Yêu cầu kết nối HTTPS!"
                });
            }

            // 12.4. Kiểm tra thông tin POS cũ
            if (yeuCau == null ||
                string.IsNullOrWhiteSpace(yeuCau.MaSTCu) ||
                string.IsNullOrWhiteSpace(yeuCau.MaPOSCu) ||
                yeuCau.UUIDCu == Guid.Empty)
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    choPhepXoa = false,
                    maLoi = "DULIEUKHONGHOPLE",
                    thongBao = "Thông tin POS cũ không hợp lệ!"
                });
            }

            // 12.5. Kiểm tra thông tin tài khoản xác nhận
            if (string.IsNullOrWhiteSpace(yeuCau.TenDN) ||
                string.IsNullOrWhiteSpace(yeuCau.MatKhau))
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    choPhepXoa = false,
                    maLoi = "THIEUTHONGTINXACTHUC",
                    thongBao = "Vui lòng nhập tên đăng nhập và mật khẩu!"
                });
            }

            // 12.6. Kiểm tra độ dài thông tin xác thực
            if (yeuCau.TenDN.Trim().Length > 256 ||
                yeuCau.MatKhau.Length > 1024)
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    choPhepXoa = false,
                    maLoi = "THONGTINXACTHUCKHONGHOPLE",
                    thongBao = "Thông tin tài khoản không hợp lệ!"
                });
            }

            // 12.7. Xác thực tài khoản và kiểm tra quyền
            // POS_DL_XOADULIEUCUCBO.
            //
            // Service chịu trách nhiệm kiểm tra:
            // - Phiên đăng nhập hiện tại.
            // - UUID của thiết bị.
            // - Tên đăng nhập và mật khẩu.
            // - Trạng thái tài khoản xác nhận.
            // - Phạm vi quản lý siêu thị.
            // - Quyền xóa dữ liệu cục bộ.
            // - Trạng thái giải phóng POS cũ.
            // - Ca bán hàng đang mở của POS cũ.
            var (choPhepXoa, maLoi, thongBao) =
                await dichVu.KiemTraXoaCucBoAsync(
                    pos.MaNV,
                    pos.MaST,
                    pos.MaPOS,
                    pos.UUID,
                    yeuCau.MaSTCu,
                    yeuCau.MaPOSCu,
                    yeuCau.UUIDCu,
                    yeuCau.TenDN,
                    yeuCau.MatKhau,
                    ct
                );

            // 12.8. Chuẩn bị kết quả phản hồi
            // Không trả về tên đăng nhập, mật khẩu hoặc hash.
            var phanHoi = new
            {
                thanhCong = choPhepXoa,
                choPhepXoa,
                maLoi,
                thongBao
            };

            // 12.9. Không cho phép xóa dữ liệu cục bộ
            if (!choPhepXoa)
            {
                return Conflict(phanHoi);
            }

            // 12.10. Cho phép xóa dữ liệu cục bộ
            return Ok(phanHoi);

        }, ct);
    }
}