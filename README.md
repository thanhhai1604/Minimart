# MiniMartManagement · CMP101

Hệ thống quản lý cửa hàng gồm ứng dụng quản trị Web và máy bán hàng Windows. Solution `MiniMartManagement.slnx` chứa hai dự án.

| Thành phần | Kiến trúc và chức năng trong mã nguồn |
| --- | --- |
| MiniMart.Web | ASP.NET Core MVC (`net10.0`), Razor, session và API POS. Quản lý sản phẩm, danh mục, tồn kho, nhập hàng, nhà cung cấp, khách hàng, nhân viên, vai trò, ca bán hàng, đơn hàng và trả hàng. |
| MiniMart.POS | WinForms (`net10.0-windows`) mở `MainForm`, dùng WebView2, tài nguyên `Assets` và `OfflinePOS`. Có mã xác thực ngoại tuyến, lưu cục bộ và đồng bộ với Web. |
| Dữ liệu | Web dùng EF Core, `MiniMartDbContext` và Npgsql 10.0.3 để truy cập PostgreSQL, kể cả PostgreSQL do Supabase cung cấp. POS cấu hình URL Web. |

## Chuẩn bị trên Windows

1. Cài Git, Visual Studio 2026 với **ASP.NET and web development** và **.NET desktop development**, .NET SDK 10.0.x, WebView2 Evergreen Runtime cho POS. Dùng Node.js 24 và npm cho test như CI. Docker Desktop ở chế độ Linux containers là tùy chọn.
2. Trong Visual Studio chọn **Clone a repository**, nhập URL GitHub của nhóm, chọn nhánh chứa bài nộp rồi mở `MiniMartManagement.slnx`. Mở PowerShell tại thư mục chứa solution. `global.json` chọn SDK 10 mới nhất đã cài từ 10.0.100.
3. Chạy các lệnh sau hoặc dùng **Build → Build Solution** cho phần .NET. NuGet khôi phục cả ClosedXML, Open XML và WebView2.

```powershell
dotnet --version
dotnet restore MiniMartManagement.slnx
dotnet build MiniMartManagement.slnx -c Release --no-restore
npm.cmd ci --prefix tests --ignore-scripts
npm.cmd test --prefix tests
node tests/IndexedDB.cjs
node testsssss/BanHang.test.cjs
```

Có thể build riêng Web trên Linux bằng `dotnet build MiniMart.Web -c Release`. Xem [phạm vi kiểm thử](docs/testing/README.md) để biết hai script còn lỗi và cách thu thập bằng chứng. Solution chưa có dự án test .NET.

## Cấu hình và chạy thủ công

**Cảnh báo ghi dữ liệu.** `MiniMart.Web/Program.cs` gọi `DatabaseSeeder.SeedAsync` mỗi lần khởi động, kể cả trong Docker. Chỉ chạy với **bản sao PostgreSQL thử nghiệm được phép ghi**, đã có schema phù hợp. Không dùng Supabase thật của nhóm. Nếu chưa có bản sao, dừng ở build và test. Kho chưa có quy trình tạo đầy đủ schema từ máy trống đã được xác minh.

Web đọc `ConnectionStrings:DefaultConnection`. Hai tệp appsettings để trống giá trị này. Trong PowerShell, nhập chuỗi Npgsql qua hộp nhập ẩn theo [hướng dẫn cấu hình](docs/deployment/README.md). Không lưu mật khẩu trong Git hoặc launchSettings.

```powershell
$env:ConnectionStrings__DefaultConnection = [Net.NetworkCredential]::new('', (Read-Host 'Chuỗi Npgsql của DB thử nghiệm' -AsSecureString)).Password
dotnet dev-certs https --trust
dotnet run --project MiniMart.Web --launch-profile https
```

Mở https://localhost:7013/ để vào trang đăng nhập. Profile `https` cũng lắng nghe HTTP ở cổng 5290. Với Visual Studio, đặt biến môi trường người dùng trước khi mở lại IDE, chọn **Set as Startup Project** cho Web, chọn profile `https` và nhấn F5.

Giữ Web đang chạy. Trong cửa sổ PowerShell khác trên Windows chạy `dotnet run --project MiniMart.POS` hoặc chọn **Debug → Start New Instance** cho POS trong IDE. Trong phần cài đặt POS, nhập URL Web `https://localhost:7013`. Dùng tài khoản thử nghiệm do nhóm cấp.

## Docker và CI

Từ thư mục gốc, build Web bằng `docker build -t minimart-web:local .`. Chỉ sau khi kiểm tra biến môi trường trỏ tới DB thử nghiệm có thể ghi, chạy thủ công bằng `docker run --rm -p 127.0.0.1:8080:8080 -e ConnectionStrings__DefaultConnection minimart-web:local`. Mở http://localhost:8080/. [Chi tiết mạng Docker](docs/deployment/README.md).

GitHub Actions chạy khi push nhánh hoặc mở/cập nhật pull request. Workflow build Web và ảnh Docker trên Ubuntu, build POS trên Windows và chạy test Node.js. Không triển khai tự động, không khởi động Web hay cần bí mật Supabase.

## Xử lý sự cố

- SDK không khớp hoặc IDE không mở được solution, kiểm tra `dotnet --list-sdks` và hai workload trên.
- Lỗi kết nối, kiểm tra tên biến có hai dấu gạch dưới, host, cổng và TLS. Xem log seeding đã che thông tin nhạy cảm. Web vẫn có thể lắng nghe sau khi seeding lỗi.
- POS trắng màn hình, kiểm tra WebView2 Runtime, chứng chỉ HTTPS, URL và thư mục tài nguyên bên cạnh tệp thực thi.
- Không chạy lần lượt các tệp SQL ở gốc để thử sửa lỗi thiếu bảng. Cần xác nhận phiên bản schema với nhóm.

## Hồ sơ môn học

[Yêu cầu](docs/requirements/README.md) · [Thiết kế](docs/design/README.md) · [Kiểm thử](docs/testing/README.md) · [Triển khai](docs/deployment/README.md) · [Khai báo AI](docs/ai/README.md)
