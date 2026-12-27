using Microsoft.EntityFrameworkCore;
using MiniMart.Web.Models;
namespace MiniMart.Web.Data
{
    // Áp dụng Primary Constructor của C# 12
    public class MiniMartDbContext(DbContextOptions<MiniMartDbContext> options) : DbContext(options)
    {
        // ======================================================
        // 1. QUẢN LÝ SIÊU THỊ VÀ PHÂN QUYỀN
        // ======================================================
        public DbSet<SieuThi> SieuThis { get; set; }
        public DbSet<VaiTro> VaiTros { get; set; }
        public DbSet<PhanQuyen> PhanQuyens { get; set; }
        public DbSet<VaiTroPhanQuyen> VaiTroPhanQuyens { get; set; }
        public DbSet<POS> POS { get; set; }
        public DbSet<NhanVien> NhanViens { get; set; }
        // ======================================================
        // 2. QUẢN LÝ KHÁCH HÀNG
        // ======================================================
        public DbSet<KhachHang> KhachHangs { get; set; }
        // ======================================================
        // 3. QUẢN LÝ SẢN PHẨM
        // ======================================================
        public DbSet<DanhMuc> DanhMucs { get; set; }
        public DbSet<Thue> Thues { get; set; }
        public DbSet<NhaCungCap> NhaCungCaps { get; set; }
        public DbSet<SanPham> SanPhams { get; set; }
        public DbSet<SanPhamTonKho> SanPhamTonKhos { get; set; }
        // ======================================================
        // 4. QUẢN LÝ NHẬP HÀNG
        // ======================================================
        public DbSet<PhieuNhap> PhieuNhaps { get; set; }
        public DbSet<ChiTietPhieuNhap> ChiTietPhieuNhaps { get; set; }
        // ======================================================
        // 5. QUẢN LÝ BÁN HÀNG
        // ======================================================
        public DbSet<CaBanHang> CaBanHangs { get; set; }
        public DbSet<TienDauCa> TienDauCas { get; set; }
        public DbSet<HoaDon> HoaDons { get; set; }
        public DbSet<ChiTietHoaDon> ChiTietHoaDons { get; set; }
        public DbSet<PTThanhToan> PTThanhToans { get; set; }
        public DbSet<ChiTietThanhToan> ChiTietThanhToans { get; set; }
        // ======================================================
        // 6. QUẢN LÝ TRẢ HÀNG
        // ======================================================
        public DbSet<TraHang> TraHangs { get; set; }
        public DbSet<ChiTietTraHang> ChiTietTraHangs { get; set; }
        // ======================================================
        // 7. QUẢN LÝ ĐỒNG BỘ POS
        // ======================================================
        // Nhật ký đồng bộ giao dịch từ POS lên Server
        public DbSet<POSNhatKyDongBo> POSNhatKyDongBos { get; set; }
        // Quản lý phiên bản dữ liệu trên Server
        public DbSet<POSPhienBanDuLieu> POSPhienBanDuLieus { get; set; }
        // Nhật ký thay đổi dữ liệu phục vụ Delta Sync
        public DbSet<POSNhatKyThayDoiDuLieu> POSNhatKyThayDoiDuLieus { get; set; }
        // ======================================================
        // 8. CẤU HÌNH ENTITY FRAMEWORK CORE
        // ======================================================
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            // ==================================================
            // 8.1. CẤU HÌNH KHÓA CHÍNH KÉP
            // ==================================================
            // Vai trò - Phân quyền
            modelBuilder.Entity<VaiTroPhanQuyen>()
                .HasKey(t => new { t.MaVaiTro, t.MaPQ });
            // Sản phẩm tồn kho
            modelBuilder.Entity<SanPhamTonKho>()
                .HasKey(t => new { t.MaST, t.MaSP });
            // Chi tiết phiếu nhập
            modelBuilder.Entity<ChiTietPhieuNhap>()
                .HasKey(t => new { t.MaPN, t.MaSP });
            // Chi tiết hóa đơn
            modelBuilder.Entity<ChiTietHoaDon>()
                .HasKey(t => new { t.MaHD, t.MaSP });
            // Chi tiết thanh toán
            modelBuilder.Entity<ChiTietThanhToan>()
                .HasKey(t => new { t.MaHD, t.MaPTTT });
            // POS - Giữ nguyên thứ tự khóa kép hiện tại
            modelBuilder.Entity<POS>()
                .HasKey(t => new { t.MaPOS, t.MaST });
            // Chi tiết trả hàng
            modelBuilder.Entity<ChiTietTraHang>()
                .HasKey(t => new { t.MaTH, t.MaSP });
            // ==================================================
            // 8.2. CẤU HÌNH QUAN HỆ TRẢ HÀNG
            // ==================================================
            modelBuilder.Entity<ChiTietTraHang>(entity =>
            {
                // Một phiếu trả hàng có nhiều chi tiết trả hàng.
                // Khi xóa phiếu trả hàng, xóa các chi tiết tương ứng.
                entity.HasOne(t => t.TraHangNavigation)
                    .WithMany(t => t.ChiTiets)
                    .HasForeignKey(t => t.MaTH)
                    .OnDelete(DeleteBehavior.Cascade);
                // Một sản phẩm có thể xuất hiện trong nhiều chi tiết trả hàng.
                entity.HasOne(t => t.SanPhamNavigation)
                    .WithMany()
                    .HasForeignKey(t => t.MaSP)
                    .OnDelete(DeleteBehavior.NoAction);
            });
            // ==================================================
            // 8.3. CẤU HÌNH NHẬT KÝ ĐỒNG BỘ POS
            // ==================================================
            modelBuilder.Entity<POSNhatKyDongBo>(entity =>
            {
                // Liên kết với POS bằng khóa kép.
                entity.HasOne<POS>()
                    .WithMany()
                    .HasForeignKey(t => new { t.MaPOS, t.MaST })
                    .OnDelete(DeleteBehavior.NoAction);
                // Liên kết với nhân viên thực hiện giao dịch.
                entity.HasOne<NhanVien>()
                    .WithMany()
                    .HasForeignKey(t => t.MaNV)
                    .OnDelete(DeleteBehavior.NoAction);
                // Thời gian đồng bộ theo múi giờ GMT+7.
                entity.Property(t => t.ThoiGianDongBo)
                    .HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh'");
                // Index hỗ trợ truy vấn theo siêu thị và POS.
                entity.HasIndex(t => new { t.MaST, t.MaPOS })
                    .HasDatabaseName("IX_POS_NHATKYDONGBO_POS");
                // Index hỗ trợ truy vấn theo thời gian đồng bộ.
                entity.HasIndex(t => t.ThoiGianDongBo)
                    .HasDatabaseName("IX_POS_NHATKYDONGBO_THOIGIAN");
                // Index hỗ trợ truy vấn theo loại giao dịch và mã tham chiếu.
                entity.HasIndex(t => new { t.LoaiGiaoDich, t.MaThamChieu })
                    .HasDatabaseName("IX_POS_NHATKYDONGBO_THAMCHIEU");
                // Index hỗ trợ truy vấn theo UUID của POS.
                entity.HasIndex(t => t.UUID)
                    .HasDatabaseName("IX_POS_NHATKYDONGBO_UUID");
            });
            // ==================================================
            // 8.4. CẤU HÌNH PHIÊN BẢN DỮ LIỆU POS
            // ==================================================
            modelBuilder.Entity<POSPhienBanDuLieu>(entity =>
            {
                entity.ToTable("POS_PHIENBANDULIEU", table =>
                {
                    // Bảng chỉ chứa một bản ghi quản lý phiên bản.
                    table.HasCheckConstraint(
                        "CK_POS_PHIENBANDULIEU_MaPhienBan",
                        "\"MaPhienBan\" = 1");
                    // Phiên bản hiện tại không nhỏ hơn phiên bản tối thiểu.
                    table.HasCheckConstraint(
                        "CK_POS_PHIENBANDULIEU_PhienBan",
                        "\"PhienBan\" >= \"PhienBanToiThieu\" AND \"PhienBanToiThieu\" >= 0");
                });
                // Khóa chính không tự động tăng.
                entity.HasKey(t => t.MaPhienBan)
                    .HasName("POS_PHIENBANDULIEU_pkey");
                entity.Property(t => t.MaPhienBan)
                    .HasDefaultValue(1)
                    .ValueGeneratedNever();
                // Phiên bản dữ liệu hiện tại.
                entity.Property(t => t.PhienBan)
                    .HasDefaultValue(0L);
                // Phiên bản tối thiểu hỗ trợ Delta Sync.
                entity.Property(t => t.PhienBanToiThieu)
                    .HasDefaultValue(0L);
                // Thời gian cập nhật phiên bản theo GMT+7.
                entity.Property(t => t.ThoiGianCapNhat)
                    .HasColumnType("timestamp without time zone")
                    .HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh'");
            });
            // ==================================================
            // 8.5. CẤU HÌNH NHẬT KÝ THAY ĐỔI DỮ LIỆU POS
            // ==================================================
            modelBuilder.Entity<POSNhatKyThayDoiDuLieu>(entity =>
            {
                entity.ToTable("POS_NHATKYTHAYDOIDULIEU", table =>
                {
                    // Chỉ chấp nhận ba loại thay đổi dữ liệu.
                    table.HasCheckConstraint(
                        "CK_POS_NHATKYTHAYDOIDULIEU_LoaiThayDoi",
                        "\"LoaiThayDoi\" IN ('INSERT', 'UPDATE', 'DELETE')");
                });
                // Phiên bản thay đổi là khóa chính.
                entity.HasKey(t => t.PhienBan)
                    .HasName("POS_NHATKYTHAYDOIDULIEU_pkey");
                // Phiên bản được cấp bởi Trigger trên Database.
                entity.Property(t => t.PhienBan)
                    .ValueGeneratedNever();
                // Tên bảng có dữ liệu thay đổi.
                entity.Property(t => t.TenBang)
                    .HasMaxLength(50)
                    .IsRequired();
                // Loại thay đổi: INSERT, UPDATE, DELETE.
                entity.Property(t => t.LoaiThayDoi)
                    .HasMaxLength(10)
                    .IsRequired();
                // Khóa chính của bản ghi được lưu dưới dạng JSONB.
                entity.Property(t => t.KhoaChinh)
                    .HasColumnType("jsonb")
                    .IsRequired();
                // Phạm vi siêu thị hiện tại.
                entity.Property(t => t.MaST)
                    .HasColumnType("character varying");
                // Phạm vi siêu thị trước khi thay đổi.
                entity.Property(t => t.MaSTCu)
                    .HasColumnType("character varying");
                // Thời gian thay đổi dữ liệu theo GMT+7.
                entity.Property(t => t.ThoiGianThayDoi)
                    .HasColumnType("timestamp without time zone")
                    .HasDefaultValueSql("CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh'");
                // Index hỗ trợ Delta Sync theo bảng và phiên bản.
                entity.HasIndex(t => new { t.TenBang, t.PhienBan })
                    .HasDatabaseName("IX_POS_NKTD_TenBang_PhienBan");
                // Index hỗ trợ Delta Sync theo siêu thị hiện tại.
                entity.HasIndex(t => new { t.MaST, t.PhienBan })
                    .HasDatabaseName("IX_POS_NKTD_MaST_PhienBan");
                // Index hỗ trợ thu hồi dữ liệu tại siêu thị cũ.
                entity.HasIndex(t => new { t.MaSTCu, t.PhienBan })
                    .HasDatabaseName("IX_POS_NKTD_MaSTCu_PhienBan");
                // Index hỗ trợ quản lý thời gian lưu nhật ký.
                entity.HasIndex(t => t.ThoiGianThayDoi)
                    .HasDatabaseName("IX_POS_NKTD_ThoiGian");
            });
            // ==================================================
            // 8.6. LƯU Ý VỀ KHÓA KÉP CỦA POS
            // ==================================================
            // KHÔNG khai báo:
            // .HasPrincipalKey(p => p.MaPOS)
            // Vì MaPOS có thể trùng giữa các siêu thị.
            // Ví dụ:
            // MNM001 - POS01
            // MNM002 - POS01
            // Nếu chỉ sử dụng MaPOS làm khóa tham chiếu,
            // EF Core có thể xác định sai đối tượng POS.
            // Nếu cần cấu hình quan hệ CaBanHang -> POS,
            // phải sử dụng đầy đủ khóa kép MaPOS + MaST
            // theo đúng thứ tự khóa chính của Model POS.
            // ==================================================
            // 8.7. CẤU HÌNH TIỀN ĐẦU CA VÀ TIỀN BỔ SUNG
            // ==================================================
            modelBuilder.Entity<TienDauCa>(entity =>
            {
                // --------------------------------------------------
                // 8.7.1. Cấu hình bảng và CHECK Constraint
                // --------------------------------------------------
                entity.ToTable("TIENDAUCA", table =>
                {
                    // Loại giao dịch:
                    // 0: Đầu ca
                    // 1: Bổ sung
                    table.HasCheckConstraint(
                        "CK_TIENDAUCA_LOAI",
                        "\"Loai\" IN (0, 1)");
                    // Kiểm tra định dạng mã giao dịch.
                    // Đầu ca: MaCa-DC-001
                    // Bổ sung: MaCa-BS-001 đến MaCa-BS-999
                    table.HasCheckConstraint(
                        "CK_TIENDAUCA_MATDC",
                        """
                        ("Loai" = 0 AND "MaTDC" = "MaCa" || '-DC-001')
                        OR
                        ("Loai" = 1
                            AND LEFT("MaTDC", LENGTH("MaCa") + 4) = "MaCa" || '-BS-'
                            AND LENGTH("MaTDC") = LENGTH("MaCa") + 7
                            AND RIGHT("MaTDC", 3) ~ '^[0-9]{3}$'
                            AND RIGHT("MaTDC", 3) <> '000')
                        """);
                    // Tiền đầu ca có thể bằng 0.
                    // Tiền bổ sung phải lớn hơn 0.
                    table.HasCheckConstraint(
                        "CK_TIENDAUCA_SOTIEN",
                        """
                        ("Loai" = 0 AND "SoTien" >= 0)
                        OR
                        ("Loai" = 1 AND "SoTien" > 0)
                        """);
                    // Khi tự mở ca, người cấp tiền và người nhận tiền
                    // phải là cùng một nhân viên.
                    table.HasCheckConstraint(
                        "CK_TIENDAUCA_NVCAPTIEN",
                        "\"Loai\" = 1 OR \"MaNVCapTien\" = \"MaNVNhanTien\"");
                    // Trạng thái giao dịch:
                    // 0: Đã hủy
                    // 1: Hiệu lực
                    table.HasCheckConstraint(
                        "CK_TIENDAUCA_TRANGTHAI",
                        "\"TrangThai\" IN (0, 1)");
                    // Giao dịch có hiệu lực không chứa thông tin hủy.
                    // Giao dịch đã hủy phải có đầy đủ thông tin hủy.
                    table.HasCheckConstraint(
                        "CK_TIENDAUCA_THONGTINHUY",
                        """
                        (
                            "TrangThai" = 1
                            AND "MaNVHuy" IS NULL
                            AND "ThoiGianHuy" IS NULL
                            AND "LyDoHuy" IS NULL
                        )
                        OR
                        (
                            "TrangThai" = 0
                            AND "MaNVHuy" IS NOT NULL
                            AND "ThoiGianHuy" IS NOT NULL
                            AND "ThoiGianHuy" >= "ThoiGian"
                            AND "LyDoHuy" IS NOT NULL
                            AND LENGTH(TRIM("LyDoHuy")) > 0
                        )
                        """);
                });
                // --------------------------------------------------
                // 8.7.2. Cấu hình khóa chính
                // --------------------------------------------------
                entity.HasKey(t => t.MaTDC)
                    .HasName("TIENDAUCA_pkey");
                // Mã giao dịch được tạo bởi Backend.
                // Không sử dụng UUID hoặc tự động tăng.
                entity.Property(t => t.MaTDC)
                    .HasMaxLength(57)
                    .ValueGeneratedNever();
                // --------------------------------------------------
                // 8.7.3. Cấu hình thuộc tính
                // --------------------------------------------------
                entity.Property(t => t.MaCa)
                    .HasMaxLength(50)
                    .IsRequired();
                entity.Property(t => t.Loai)
                    .HasDefaultValue(0)
                    .IsRequired();
                entity.Property(t => t.SoTien)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m)
                    .IsRequired();
                entity.Property(t => t.MaNVCapTien)
                    .HasMaxLength(20)
                    .IsRequired();
                entity.Property(t => t.MaNVNhanTien)
                    .HasMaxLength(20)
                    .IsRequired();
                // Thời gian giao dịch được Backend xác định.
                entity.Property(t => t.ThoiGian)
                    .HasColumnType("timestamp without time zone")
                    .HasDefaultValueSql("CURRENT_TIMESTAMP")
                    .IsRequired();
                entity.Property(t => t.GhiChu)
                    .HasColumnType("text")
                    .IsRequired(false);
                // Trạng thái mặc định của giao dịch là hiệu lực.
                entity.Property(t => t.TrangThai)
                    .HasDefaultValue(1)
                    .HasSentinel(1)
                    .IsRequired();
                // Nhân viên xác nhận hủy tiền.
                entity.Property(t => t.MaNVHuy)
                    .HasMaxLength(20)
                    .IsRequired(false);
                // Thời gian xác nhận hủy tiền.
                entity.Property(t => t.ThoiGianHuy)
                    .HasColumnType("timestamp without time zone")
                    .IsRequired(false);
                // Lý do hủy giao dịch.
                entity.Property(t => t.LyDoHuy)
                    .HasColumnType("text")
                    .IsRequired(false);
                // --------------------------------------------------
                // 8.7.4. Quan hệ với bảng CABANHANG
                // --------------------------------------------------
                // Một ca bán hàng có nhiều giao dịch cấp tiền.
                // Không cho phép xóa ca khi còn lịch sử cấp tiền.
                entity.HasOne(t => t.CaBanHang)
                    .WithMany(t => t.DanhSachTienDauCa)
                    .HasForeignKey(t => t.MaCa)
                    .HasConstraintName("TIENDAUCA_MaCa_fkey")
                    .OnDelete(DeleteBehavior.NoAction);
                // --------------------------------------------------
                // 8.7.5. Quan hệ với nhân viên cấp tiền
                // --------------------------------------------------
                // Một nhân viên có thể cấp tiền nhiều lần.
                // Không xóa lịch sử khi xóa nhân viên.
                entity.HasOne(t => t.NhanVienCapTien)
                    .WithMany()
                    .HasForeignKey(t => t.MaNVCapTien)
                    .HasConstraintName("TIENDAUCA_MaNVCapTien_fkey")
                    .OnDelete(DeleteBehavior.NoAction);
                // --------------------------------------------------
                // 8.7.6. Quan hệ với nhân viên nhận tiền
                // --------------------------------------------------
                // Một nhân viên có thể nhận tiền nhiều lần.
                // Không xóa lịch sử khi xóa nhân viên.
                entity.HasOne(t => t.NhanVienNhanTien)
                    .WithMany()
                    .HasForeignKey(t => t.MaNVNhanTien)
                    .HasConstraintName("TIENDAUCA_MaNVNhanTien_fkey")
                    .OnDelete(DeleteBehavior.NoAction);
                // --------------------------------------------------
                // 8.7.7. Quan hệ với nhân viên xác nhận hủy tiền
                // --------------------------------------------------
                // Một nhân viên có thể xác nhận hủy nhiều giao dịch.
                // Chỉ có thông tin nhân viên hủy khi giao dịch đã hủy.
                // Không cho phép xóa nhân viên khi còn lịch sử hủy.
                entity.HasOne(t => t.NhanVienHuy)
                    .WithMany()
                    .HasForeignKey(t => t.MaNVHuy)
                    .HasConstraintName("FK_TIENDAUCA_NVHUY")
                    .OnDelete(DeleteBehavior.NoAction)
                    .IsRequired(false);
                // --------------------------------------------------
                // 8.7.8. Cấu hình Unique Index
                // --------------------------------------------------
                // Mỗi ca chỉ được có tối đa một giao dịch đầu ca.
                entity.HasIndex(t => t.MaCa, "UX_TIENDAUCA_DAUCA")
                    .HasDatabaseName("UX_TIENDAUCA_DAUCA")
                    .IsUnique()
                    .HasFilter("\"Loai\" = 0");
                // --------------------------------------------------
                // 8.7.9. Cấu hình Index hỗ trợ truy vấn
                // --------------------------------------------------
                // Hỗ trợ truy vấn lịch sử cấp tiền theo mã ca.
                entity.HasIndex(t => t.MaCa, "IX_TIENDAUCA_MACA")
                    .HasDatabaseName("IX_TIENDAUCA_MACA");
            });
        }
    }
}