﻿using Microsoft.EntityFrameworkCore;

namespace MiniMart.Web.Data
{
    public static class DatabaseSeeder
    {
        // ==========================================================
        // 1. ĐIỀU PHỐI QUÁ TRÌNH KHỞI TẠO DỮ LIỆU
        // ==========================================================
        public static async Task SeedAsync(MiniMartDbContext context)
        {
            // Sử dụng Transaction để đảm bảo tính toàn vẹn dữ liệu
            await using var transaction = await context.Database.BeginTransactionAsync();

            // Khởi tạo vai trò quản trị viên
            await SeedRolesAsync(context);

            // Khởi tạo toàn bộ phân quyền WEB
            await SeedWEBPermissionsAsync(context);

            // Khởi tạo toàn bộ phân quyền POS
            await SeedPOSPermissionsAsync(context);

            // Cấp quyền mặc định cho tất cả vai trò
            await SeedDefaultRolePermissionsAsync(context);

            // Cấp 8 quyền mặc định cho vai trò VT01
            await SeedAdminPermissionsAsync(context);

            // Khởi tạo tài khoản Admin mặc định
            await SeedAdminAsync(context);
            await SeedKhachVangLaiAsync(context);

            // Xác nhận hoàn tất quá trình khởi tạo
            await transaction.CommitAsync();
        }

        // ==========================================================
        // 2. KHỞI TẠO VAI TRÒ QUẢN TRỊ VIÊN
        // ==========================================================
        private static async Task SeedRolesAsync(MiniMartDbContext context)
        {
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "VAITRO" ("MaVaiTro", "TenVaiTro")
                VALUES
                    ('VT01', 'Quản trị viên')
                ON CONFLICT ("MaVaiTro") DO NOTHING;
                """);
        }

        // ==========================================================
        // 3. KHỞI TẠO TOÀN BỘ PHÂN QUYỀN WEB
        // ==========================================================
        private static async Task SeedWEBPermissionsAsync(MiniMartDbContext context)
        {
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "PHANQUYEN" ("MaPQ", "TenPQ", "NenTang", "QuyenCha", "MoTa")
                VALUES
                ('WEB', 'Back Office', 'WEB', NULL, 'Trang chủ quản trị hệ thống Back Office'),

                -- Bán hàng
                ('WEB_BANHANG', 'Bán hàng', 'WEB', 'WEB', 'Quản lý các hoạt động bán hàng'),
                ('WEB_BH_CA', 'Ca bán hàng', 'WEB', 'WEB_BANHANG', 'Quản lý ca bán hàng của nhân viên'),
                ('WEB_BH_CA_DONG', 'Đóng ca bán hàng', 'WEB', 'WEB_BH_CA', 'Thực hiện đóng ca bán hàng'),
                ('WEB_BH_CA_XEM', 'Xem ca bán hàng', 'WEB', 'WEB_BH_CA', 'Xem thông tin ca bán hàng'),
                ('WEB_BH_DONHANG', 'Đơn hàng', 'WEB', 'WEB_BANHANG', 'Quản lý hóa đơn và đơn hàng bán ra'),
                ('WEB_BH_DH_HOANTHANH', 'Hoàn thành đơn hàng', 'WEB', 'WEB_BH_DONHANG', 'Chuyển trạng thái đơn hàng thành hoàn thành'),
                ('WEB_BH_DH_HUY', 'Hủy đơn hàng', 'WEB', 'WEB_BH_DONHANG', 'Hủy đơn hàng'),
                ('WEB_BH_DH_IN', 'In đơn hàng', 'WEB', 'WEB_BH_DONHANG', 'In hóa đơn đơn hàng'),
                ('WEB_BH_DH_XEM', 'Xem đơn hàng', 'WEB', 'WEB_BH_DONHANG', 'Xem danh sách và chi tiết đơn hàng'),
                ('WEB_BH_TRAHANG', 'Lịch sử trả hàng', 'WEB', 'WEB_BANHANG', 'Quản lý lịch sử trả hàng của khách'),
                ('WEB_BH_TH_IN', 'In chi tiết trả hàng', 'WEB', 'WEB_BH_TRAHANG', 'In phiếu trả hàng'),
                ('WEB_BH_TH_XEM', 'Xem chi tiết trả hàng', 'WEB', 'WEB_BH_TRAHANG', 'Xem chi tiết lịch sử trả hàng'),

                -- Hàng hóa
                ('WEB_HANGHOA', 'Hàng hóa', 'WEB', 'WEB', 'Quản lý kho hàng và danh mục sản phẩm'),
                ('WEB_HH_DANHMUC', 'Danh mục', 'WEB', 'WEB_HANGHOA', 'Quản lý danh mục hàng hóa'),
                ('WEB_HH_DM_SUA', 'Sửa danh mục', 'WEB', 'WEB_HH_DANHMUC', 'Sửa tên danh mục'),
                ('WEB_HH_DM_THEM', 'Thêm danh mục', 'WEB', 'WEB_HH_DANHMUC', 'Thêm danh mục mới'),
                ('WEB_HH_DM_XEM', 'Xem danh mục', 'WEB', 'WEB_HH_DANHMUC', 'Xem danh mục hàng hóa'),
                ('WEB_HH_DM_XOA', 'Xóa danh mục', 'WEB', 'WEB_HH_DANHMUC', 'Xóa danh mục'),
                ('WEB_HH_NHAPHANG', 'Nhập hàng', 'WEB', 'WEB_HANGHOA', 'Quản lý các phiếu nhập hàng từ nhà cung cấp'),
                ('WEB_HH_NH_CAPNHAT', 'Cập nhật phiếu nhập hàng', 'WEB', 'WEB_HH_NHAPHANG', 'Cập nhật phiếu nhập hàng'),
                ('WEB_HH_NH_HUY', 'Hủy phiếu nhập hàng', 'WEB', 'WEB_HH_NHAPHANG', 'Hủy phiếu nhập hàng'),
                ('WEB_HH_NH_THEM', 'Thêm phiếu nhập hàng', 'WEB', 'WEB_HH_NHAPHANG', 'Tạo phiếu nhập hàng mới'),
                ('WEB_HH_NH_XEM', 'Xem phiếu nhập hàng', 'WEB', 'WEB_HH_NHAPHANG', 'Xem danh sách phiếu nhập'),
                ('WEB_HH_SANPHAM', 'Sản phẩm', 'WEB', 'WEB_HANGHOA', 'Quản lý thông tin sản phẩm chi tiết'),
                ('WEB_HH_SP_SUA', 'Sửa sản phẩm', 'WEB', 'WEB_HH_SANPHAM', 'Sửa thông tin sản phẩm'),
                ('WEB_HH_SP_THEM', 'Thêm sản phẩm', 'WEB', 'WEB_HH_SANPHAM', 'Thêm sản phẩm mới'),
                ('WEB_HH_SP_XEM', 'Xem sản phẩm', 'WEB', 'WEB_HH_SANPHAM', 'Xem danh sách sản phẩm'),
                ('WEB_HH_SP_XOA', 'Xóa sản phẩm', 'WEB', 'WEB_HH_SANPHAM', 'Xóa sản phẩm'),
                ('WEB_HH_SANPHAMTONKHO', 'Sản phẩm tồn kho', 'WEB', 'WEB_HANGHOA', 'Quản lý số lượng tồn kho sản phẩm'),
                ('WEB_HH_SPTK_CAPNHAT', 'Cập nhật sản phẩm tồn kho', 'WEB', 'WEB_HH_SANPHAMTONKHO', 'Cập nhật thông tin tồn kho'),
                ('WEB_HH_SPTK_DONGBO', 'Đồng bộ sản phẩm tồn kho', 'WEB', 'WEB_HH_SANPHAMTONKHO', 'Đồng bộ sản phẩm tồn kho'),
                ('WEB_HH_SPTK_XEM', 'Xem sản phẩm tồn kho', 'WEB', 'WEB_HH_SANPHAMTONKHO', 'Xem báo cáo tồn kho'),
                ('WEB_HH_THUE', 'Thuế', 'WEB', 'WEB_HANGHOA', 'Quản lý các mức thuế áp dụng cho hàng hóa'),
                ('WEB_HH_THUE_SUA', 'Sửa thuế', 'WEB', 'WEB_HH_THUE', 'Sửa thông tin thuế'),
                ('WEB_HH_THUE_THEM', 'Thêm thuế', 'WEB', 'WEB_HH_THUE', 'Thêm loại thuế mới'),
                ('WEB_HH_THUE_XEM', 'Xem thuế', 'WEB', 'WEB_HH_THUE', 'Xem danh sách loại thuế'),
                ('WEB_HH_THUE_XOA', 'Xóa thuế', 'WEB', 'WEB_HH_THUE', 'Xóa loại thuế'),

                -- Hệ thống
                ('WEB_HETHONG', 'Hệ thống', 'WEB', 'WEB', 'Cấu hình và thiết lập hệ thống'),
                ('WEB_HT_PTTT', 'Cấu hình phương thức thanh toán', 'WEB', 'WEB_HETHONG', 'Cấu hình các phương thức thanh toán'),
                ('WEB_HT_PTTT_SUA', 'Sửa phương thức thanh toán', 'WEB', 'WEB_HT_PTTT', 'Sửa phương thức thanh toán'),
                ('WEB_HT_PTTT_THEM', 'Thêm phương thức thanh toán', 'WEB', 'WEB_HT_PTTT', 'Thêm phương thức thanh toán mới'),
                ('WEB_HT_PTTT_XEM', 'Xem phương thức thanh toán', 'WEB', 'WEB_HT_PTTT', 'Xem phương thức thanh toán'),
                ('WEB_HT_PTTT_XOA', 'Xóa phương thức thanh toán', 'WEB', 'WEB_HT_PTTT', 'Xóa phương thức thanh toán'),
                ('WEB_HT_TAIKHOAN', 'Tài khoản của tôi', 'WEB', 'WEB_HETHONG', 'Quản lý tài khoản cá nhân'),
                ('WEB_HT_VAITRO', 'Vai trò nhân viên', 'WEB', 'WEB_HETHONG', 'Quản lý vai trò và phân quyền nhân viên'),
                ('WEB_HT_VT_SUA', 'Sửa vai trò nhân viên', 'WEB', 'WEB_HT_VAITRO', 'Sửa quyền của vai trò'),
                ('WEB_HT_VT_THEM', 'Thêm vai trò nhân viên', 'WEB', 'WEB_HT_VAITRO', 'Thêm vai trò mới'),
                ('WEB_HT_VT_XEM', 'Xem vai trò nhân viên', 'WEB', 'WEB_HT_VAITRO', 'Xem danh sách vai trò'),
                ('WEB_HT_VT_XOA', 'Xóa vai trò nhân viên', 'WEB', 'WEB_HT_VAITRO', 'Xóa vai trò'),

                -- Khách hàng
                ('WEB_KHACHHANG', 'Khách hàng', 'WEB', 'WEB', 'Quản lý thông tin khách hàng'),
                ('WEB_KH_SUA', 'Sửa khách hàng', 'WEB', 'WEB_KHACHHANG', 'Sửa thông tin khách hàng'),
                ('WEB_KH_THEM', 'Thêm khách hàng', 'WEB', 'WEB_KHACHHANG', 'Thêm khách hàng mới'),
                ('WEB_KH_XEM', 'Xem khách hàng', 'WEB', 'WEB_KHACHHANG', 'Xem danh sách khách hàng'),
                ('WEB_KH_XOA', 'Xóa khách hàng', 'WEB', 'WEB_KHACHHANG', 'Xóa khách hàng'),

                -- Quản lý
                ('WEB_QUANLY', 'Quản lý', 'WEB', 'WEB', 'Nhóm chức năng quản lý hệ thống chung'),
                ('WEB_QL_NHACUNGCAP', 'Nhà cung cấp', 'WEB', 'WEB_QUANLY', 'Quản lý danh sách nhà cung cấp hàng hóa'),
                ('WEB_QL_NCC_SUA', 'Sửa nhà cung cấp', 'WEB', 'WEB_QL_NHACUNGCAP', 'Cập nhật thông tin nhà cung cấp'),
                ('WEB_QL_NCC_THEM', 'Thêm nhà cung cấp', 'WEB', 'WEB_QL_NHACUNGCAP', 'Thêm mới nhà cung cấp'),
                ('WEB_QL_NCC_XEM', 'Xem nhà cung cấp', 'WEB', 'WEB_QL_NHACUNGCAP', 'Xem thông tin nhà cung cấp'),
                ('WEB_QL_NCC_XOA', 'Xóa nhà cung cấp', 'WEB', 'WEB_QL_NHACUNGCAP', 'Xóa nhà cung cấp'),
                ('WEB_QL_NHANVIEN', 'Nhân viên', 'WEB', 'WEB_QUANLY', 'Quản lý hồ sơ nhân sự và tài khoản'),
                ('WEB_QL_NV_SUA', 'Sửa nhân viên', 'WEB', 'WEB_QL_NHANVIEN', 'Chỉnh sửa thông tin và phân quyền nhân viên'),
                ('WEB_QL_NV_THEM', 'Thêm nhân viên', 'WEB', 'WEB_QL_NHANVIEN', 'Thêm mới nhân viên vào hệ thống'),
                ('WEB_QL_NV_XEM', 'Xem nhân viên', 'WEB', 'WEB_QL_NHANVIEN', 'Xem danh sách và thông tin chi tiết nhân viên'),
                ('WEB_QL_NV_XOA', 'Xóa nhân viên', 'WEB', 'WEB_QL_NHANVIEN', 'Xóa hoặc vô hiệu hóa tài khoản nhân viên'),
                ('WEB_QL_POS', 'POS', 'WEB', 'WEB_QUANLY', 'Quản lý máy bán hàng POS'),
                ('WEB_QL_POS_HUYLIENKET', 'Hủy liên kết POS', 'WEB', 'WEB_QL_POS', 'Hủy liên kết giữa thiết bị và máy POS đã đăng ký'),
                ('WEB_QL_POS_SUA', 'Sửa POS', 'WEB', 'WEB_QL_POS', 'Cấu hình và sửa thông tin máy POS'),
                ('WEB_QL_POS_THEM', 'Thêm POS', 'WEB', 'WEB_QL_POS', 'Thêm máy POS mới'),
                ('WEB_QL_POS_XEM', 'Xem POS', 'WEB', 'WEB_QL_POS', 'Xem danh sách thiết bị POS'),
                ('WEB_QL_POS_XOA', 'Xóa POS', 'WEB', 'WEB_QL_POS', 'Xóa máy POS khỏi hệ thống'),
                ('WEB_QL_SIEUTHI', 'Siêu thị', 'WEB', 'WEB_QUANLY', 'Quản lý danh sách các siêu thị trong hệ thống'),
                ('WEB_QL_ST_SUA', 'Sửa siêu thị', 'WEB', 'WEB_QL_SIEUTHI', 'Chỉnh sửa thông tin siêu thị'),
                ('WEB_QL_ST_THEM', 'Thêm siêu thị', 'WEB', 'WEB_QL_SIEUTHI', 'Thêm mới siêu thị vào hệ thống'),
                ('WEB_QL_ST_XEM', 'Xem siêu thị', 'WEB', 'WEB_QL_SIEUTHI', 'Xem danh sách và chi tiết thông tin siêu thị'),
                ('WEB_QL_ST_XOA', 'Xóa siêu thị', 'WEB', 'WEB_QL_SIEUTHI', 'Xóa hoặc ngừng hoạt động siêu thị'),

                -- Thống kê
                ('WEB_THONGKE', 'Thống kê', 'WEB', 'WEB', 'Xem các loại thống kê báo cáo'),
                ('WEB_TK_DOANHTHU', 'Thống kê doanh thu tổng hợp', 'WEB', 'WEB_THONGKE', 'Thống kê tổng hợp doanh thu'),
                ('WEB_TK_DONHANGKHTT', 'Thống kê đơn hàng theo khách hàng thân thiết', 'WEB', 'WEB_THONGKE', 'Thống kê đơn hàng theo khách hàng thân thiết'),
                ('WEB_TK_TRAHANG', 'Thống kê trả hàng', 'WEB', 'WEB_THONGKE', 'Thống kê hàng hóa trả lại'),
                ('WEB_TK_TTDIEMTHUONG', 'Thống kê đơn hàng thanh toán điểm thưởng', 'WEB', 'WEB_THONGKE', 'Thống kê đơn hàng thanh toán điểm thưởng'),

                -- Tổng Quan
                ('WEB_TONGQUAN', 'Tổng Quan', 'WEB', 'WEB', 'Xem thông tin tổng quan và báo cáo nhanh')
                ON CONFLICT ("MaPQ") DO UPDATE SET
                    "TenPQ" = EXCLUDED."TenPQ",
                    "NenTang" = EXCLUDED."NenTang",
                    "QuyenCha" = EXCLUDED."QuyenCha",
                    "MoTa" = EXCLUDED."MoTa";
                """);
        }

        // ==========================================================
        // 4. KHỞI TẠO TOÀN BỘ PHÂN QUYỀN POS
        // ==========================================================
        private static async Task SeedPOSPermissionsAsync(MiniMartDbContext context)
        {
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "PHANQUYEN" ("MaPQ", "TenPQ", "NenTang", "QuyenCha", "MoTa")
                VALUES
                ('POS', 'Truy cập POS', 'POS', NULL, 'Cho phép truy cập hệ thống máy bán hàng POS'),

                -- Bán hàng trên POS
                ('POS_BANHANG', 'Bán hàng trên POS', 'POS', 'POS', 'Thực hiện các nghiệp vụ bán hàng tại quầy'),
                ('POS_BH_BOSUNGTIENDAUCA', 'Bổ sung tiền đầu ca', 'POS', 'POS_BANHANG', 'Bổ sung số tiền mặt đầu ca bán hàng'),
                ('POS_BH_CABANHANG', 'Ca bán hàng', 'POS', 'POS_BANHANG', 'Xem danh sách ca bán hàng'),
                ('POS_BH_GIAMSOLUONG', 'Giảm số lượng sản phẩm', 'POS', 'POS_BANHANG', 'Xác nhận giảm số lượng sản phẩm trong đơn hàng đang bán'),
                ('POS_BH_HUYDONDABAN', 'Hủy đơn hàng đã bán', 'POS', 'POS_BANHANG', 'Xác nhận hủy đơn hàng đã bán'),
                ('POS_BH_HUYDONDANGBAN', 'Hủy đơn hàng đang bán', 'POS', 'POS_BANHANG', 'Xác nhận hủy đơn hàng đang bán và đơn lưu tạm'),
                ('POS_BH_HUYSANPHAM', 'Hủy sản phẩm', 'POS', 'POS_BANHANG', 'Xác nhận hủy sản phẩm khỏi đơn hàng đang bán'),
                ('POS_BH_HUYTIENDAUCA', 'Hủy tiền đầu ca', 'POS', 'POS_BANHANG', 'Hủy số tiền mặt đầu ca bán hàng hoặc số tiền mặt bổ sung'),
                ('POS_BH_LUUDONHANG', 'Lưu tạm đơn hàng', 'POS', 'POS_BANHANG', 'Lưu tạm đơn hàng chưa hoàn tất thanh toán'),
                ('POS_BH_PHUCHOIDONLUUTAM', 'Phục hồi đơn hàng lưu tạm', 'POS', 'POS_BANHANG', 'Khôi phục đơn hàng đã lưu tạm để tiếp tục xử lý'),
                ('POS_BH_QUANLYCA', 'Quản lý ca bán hàng', 'POS', 'POS_BANHANG', 'Quản lý danh sách ca bán hàng của tất cả nhân viên trong siêu thị'),
                ('POS_BH_TRAHANG', 'Thực hiện trả hàng', 'POS', 'POS_BANHANG', 'Thực hiện trả hàng tại quầy'),

                -- Cấu hình POS
                ('POS_CAUHINH', 'Cấu hình POS', 'POS', 'POS', 'Truy cập chức năng thiết lập cấu hình máy POS'),
                ('POS_CH_HUYLIENKET', 'Hủy liên kết POS', 'POS', 'POS_CAUHINH', 'Hủy liên kết giữa thiết bị và máy POS đã đăng ký'),
                ('POS_CH_LUUPOS', 'Lưu cấu hình POS', 'POS', 'POS_CAUHINH', 'Lưu các thông tin cấu hình của máy POS'),
                ('POS_CH_LUU_PTTT', 'Lưu phương thức thanh toán', 'POS', 'POS_CAUHINH', 'Thiết lập và lưu các phương thức thanh toán trên POS'),

                -- Xem doanh thu bán hàng
                ('POS_DOANHTHU', 'Xem doanh thu bán hàng', 'POS', 'POS', 'Xem thông tin doanh thu bán hàng trên POS'),

                -- Quản lý dữ liệu POS
                ('POS_DULIEU', 'Quản lý dữ liệu POS', 'POS', 'POS', 'Truy cập chức năng quản lý dữ liệu trên máy POS'),
                ('POS_DL_SANPHAM', 'Quản lý dữ liệu sản phẩm', 'POS', 'POS_DULIEU', 'Quản lý dữ liệu sản phẩm được lưu trên máy POS'),
                ('POS_DL_SP_DONGBO', 'Đồng bộ dữ liệu sản phẩm', 'POS', 'POS_DL_SANPHAM', 'Đồng bộ dữ liệu sản phẩm từ hệ thống về máy POS'),
                ('POS_DL_SP_XOA', 'Xóa dữ liệu sản phẩm trên POS', 'POS', 'POS_DL_SANPHAM', 'Xóa dữ liệu sản phẩm được lưu cục bộ trên máy POS'),
                ('POS_DL_XOADULIEUCUCBO', 'Xóa dữ liệu cục bộ', 'POS', 'POS_DULIEU', 'Xác nhận xóa dữ liệu cục bộ được lưu trên máy POS'),

                -- Kết ca bán hàng
                ('POS_KETCA', 'Kết ca bán hàng', 'POS', 'POS', 'Thực hiện kết thúc ca và đối soát tiền bán hàng'),

                -- Mở khóa tạm POS
                ('POS_MOKHOA', 'Mở khóa tạm POS', 'POS', 'POS', 'Mở khóa máy POS đang bị khóa tạm thời')
                ON CONFLICT ("MaPQ") DO UPDATE SET
                    "TenPQ" = EXCLUDED."TenPQ",
                    "NenTang" = EXCLUDED."NenTang",
                    "QuyenCha" = EXCLUDED."QuyenCha",
                    "MoTa" = EXCLUDED."MoTa";
                """);
        }

        // ==========================================================
        // 5. CẤP QUYỀN MẶC ĐỊNH CHO TẤT CẢ VAI TRÒ
        // ==========================================================
        private static async Task SeedDefaultRolePermissionsAsync(MiniMartDbContext context)
        {
            // Tất cả vai trò đều được cấp hai quyền mặc định:
            // WEB_HETHONG: Hiển thị và truy cập nhóm chức năng Hệ thống.
            // WEB_HT_TAIKHOAN: Truy cập trang Tài khoản của tôi.

            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "VAITRO_PHANQUYEN" ("MaVaiTro", "MaPQ")
                SELECT vt."MaVaiTro", pq."MaPQ"
                FROM "VAITRO" vt
                CROSS JOIN "PHANQUYEN" pq
                WHERE pq."MaPQ" IN (
                    'WEB_HETHONG',
                    'WEB_HT_TAIKHOAN'
                )
                ON CONFLICT ("MaVaiTro", "MaPQ") DO NOTHING;
                """);
        }

        // ==========================================================
        // 6. CẤP 8 QUYỀN MẶC ĐỊNH CHO VAI TRÒ VT01
        // ==========================================================
        private static async Task SeedAdminPermissionsAsync(MiniMartDbContext context)
        {
            // Đảm bảo quản trị viên có quyền truy cập Back Office,
            // quản lý tài khoản cá nhân và quản lý vai trò nhân viên.
            // Các quyền đã tồn tại sẽ được giữ nguyên.

            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "VAITRO_PHANQUYEN" ("MaVaiTro", "MaPQ")
                VALUES

                -- Quyền truy cập Back Office
                ('VT01', 'WEB'),

                -- Quyền truy cập hệ thống
                ('VT01', 'WEB_HETHONG'),

                -- Quyền quản lý tài khoản cá nhân
                ('VT01', 'WEB_HT_TAIKHOAN'),

                -- Quyền quản lý vai trò nhân viên
                ('VT01', 'WEB_HT_VAITRO'),
                ('VT01', 'WEB_HT_VT_XEM'),
                ('VT01', 'WEB_HT_VT_THEM'),
                ('VT01', 'WEB_HT_VT_SUA'),
                ('VT01', 'WEB_HT_VT_XOA')

                ON CONFLICT ("MaVaiTro", "MaPQ") DO NOTHING;
                """);
        }

        // ==========================================================
        // 7. KHỞI TẠO TÀI KHOẢN ADMIN MẶC ĐỊNH
        // ==========================================================
        private static async Task SeedAdminAsync(MiniMartDbContext context)
        {
            // Khởi tạo tài khoản Admin thuộc vai trò quản trị viên VT01.
            // Mật khẩu được lưu dưới dạng Hash.
            // MaST bằng NULL để tài khoản không bị giới hạn theo siêu thị.
            // Không ghi đè tài khoản Admin nếu đã tồn tại.

            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "NHANVIEN"
                (
                    "MaNV", "HoTen", "TenDN", "MatKhau","SoDT", "TrangThai", "MaST", "MaVaiTro"
                )
                VALUES
                    ('Admin', 'Quản trị viên', 'admin', 'AQAAAAEAAYagAAAAEAECAwQFBgcICQoLDA0ODxCBfRtN+WoKNKCmzhZEMIjXG2OT+H3q6RpR+meX+K75Bg==', NULL, 1, NULL, 'VT01')

                ON CONFLICT DO NOTHING;
                """);
        }
        // ==========================================================
        // 8. KHỞI TẠO KHÁCH HÀNG VÃNG LAI MẶC ĐỊNH
        // ==========================================================
        private static async Task SeedKhachVangLaiAsync(MiniMartDbContext context)
        {
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "KHACHHANG"
                (
                    "MaKH", "TenKH", "Email", "DiaChi", "SoDT", "DiemTichLuy", "DiemSuDung", "DiemKhaDung"
                )
                VALUES
                    ('KHVLMINIMART', 'Khách hàng vãng lai', NULL, NULL, NULL, 0, 0, 0)
                ON CONFLICT ("MaKH") DO NOTHING;
                """);
        }
    }
}