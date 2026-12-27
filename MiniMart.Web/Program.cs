using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using MiniMart.Web.Data;
using MiniMart.Web.Models;
using MiniMart.Web.Services;
using MiniMart.Web.Services.MoMo;

namespace MiniMart.Web
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // ==================================================
            // 1. KẾT NỐI CƠ SỞ DỮ LIỆU POSTGRESQL (SUPABASE)
            // ==================================================
            builder.Services.AddDbContext<MiniMartDbContext>(options =>
                options.UseNpgsql(
                    builder.Configuration.GetConnectionString("DefaultConnection")));

            // ==================================================
            // 2. PASSWORD HASHER CHO NHÂN VIÊN
            // ==================================================
            builder.Services.AddScoped<
                IPasswordHasher<NhanVien>,
                PasswordHasher<NhanVien>>();

            // ==================================================
            // 3. CẤU HÌNH SESSION
            // ==================================================
            builder.Services.AddDistributedMemoryCache();

            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });

            // ==================================================
            // 4. ĐĂNG KÝ MVC (CONTROLLERS VÀ VIEWS)
            // ==================================================
            builder.Services.AddControllersWithViews();

            // Đăng ký Service đồng bộ dữ liệu POS.
            builder.Services.AddScoped<POSDongBoService>();

            // Đăng ký cấu hình và Service thanh toán MoMo (Sandbox / Production).
            builder.Services.AddDataProtection();
            builder.Services.Configure<MoMoOptions>(
                builder.Configuration.GetSection("MoMo"));
            builder.Services.AddHttpClient("MoMo", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
            });
            builder.Services.AddScoped<IMoMoConfigService, MoMoConfigService>();
            builder.Services.AddScoped<IMoMoPaymentService, MoMoPaymentService>();

            // ==================================================
            // 5. BUILD APPLICATION
            // ==================================================
            var app = builder.Build();

            // ==================================================
            // 6. KHỞI TẠO DỮ LIỆU MẶC ĐỊNH (DATABASE SEEDING)
            // ==================================================
            // - Khởi tạo vai trò quản trị viên VT01
            // - Khởi tạo toàn bộ 83 quyền WEB
            // - Khởi tạo toàn bộ 16 quyền POS
            // - Cấp 8 quyền mặc định cho VT01
            // - Khởi tạo tài khoản Admin
            // - Không ghi đè dữ liệu đã tồn tại

            using (var scope = app.Services.CreateScope())
            {
                var context = scope.ServiceProvider
                    .GetRequiredService<MiniMartDbContext>();

                try
                {
                    app.Logger.LogInformation(
                        "Starting database seeding...");

                    await DatabaseSeeder.SeedAsync(context);

                    app.Logger.LogInformation(
                        "Database seeding completed successfully.");
                }
                catch (Exception ex)
                {
                    app.Logger.LogError(
                        ex,
                        "An error occurred during database seeding.");
                }
            }

            // ==================================================
            // 7. XỬ LÝ LỖI HỆ THỐNG TRONG PRODUCTION
            // ==================================================
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            // ==================================================
            // 8. XỬ LÝ MÃ LỖI HTTP (404, 403...)
            // ==================================================
            // Chạy lại action Home/NotFound/{mã lỗi}
            // Giữ nguyên đường dẫn trên thanh địa chỉ
            app.UseStatusCodePagesWithReExecute("/Home/NotFound/{0}");

            // ==================================================
            // 9. CHUYỂN HƯỚNG HTTP SANG HTTPS
            // ==================================================
            app.UseHttpsRedirection();

            // ==================================================
            // 10. CẤU HÌNH ROUTING
            // ==================================================
            app.UseRouting();

            // ==================================================
            // 11. KÍCH HOẠT SESSION
            // ==================================================
            app.UseSession();

            // ==================================================
            // 12. KÍCH HOẠT AUTHORIZATION
            // ==================================================
            app.UseAuthorization();

            // ==================================================
            // 13. CẤU HÌNH TÀI NGUYÊN TĨNH
            // ==================================================
            app.MapStaticAssets();

            // ==================================================
            // 14. CẤU HÌNH API CONTROLLERS (POS API)
            // ==================================================
            app.MapControllers();

            // ==================================================
            // 15. CẤU HÌNH ROUTE MẶC ĐỊNH (BACK OFFICE)
            // ==================================================
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Account}/{action=Login}/{id?}")
                .WithStaticAssets();

            // ==================================================
            // 16. KHỞI ĐỘNG ỨNG DỤNG
            // ==================================================
            await app.RunAsync();
        }
    }
}