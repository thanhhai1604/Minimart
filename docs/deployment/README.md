# Triển khai thử nghiệm

## Điều kiện

Làm theo [hướng dẫn công cụ và build](../../README.md). Không cần DB để build. Trước khi chạy Web, lấy bản sao PostgreSQL đã có bảng, quyền và dữ liệu thử nghiệm từ nhóm qua kênh riêng. Ghi nguồn schema [chưa có], phiên bản [chưa xác nhận] và cách cấp tài khoản thử [chưa có]. Không đưa bản sao chứa dữ liệu cá nhân vào Git.

**Web tự chạy DatabaseSeeder khi khởi động.** Không chạy nếu chưa xác nhận đích là DB thử nghiệm riêng được phép thay đổi. Không có tùy chọn tắt seeder trong Program.cs hiện tại.

## Chạy cục bộ

Mẫu Npgsql chỉ mô tả định dạng. Thay các trường trong ngoặc bằng thông tin được cấp. Với Supabase thử nghiệm, lấy đúng host, port, database, user và yêu cầu TLS của endpoint PostgreSQL. Khóa API không thay thế mật khẩu PostgreSQL.

```text
Host=<host>;Port=<port>;Database=<database>;Username=<user>;Password=<password>;SSL Mode=<mode>
```

Trong PowerShell tại gốc repo, nhập toàn bộ chuỗi khi được hỏi. Biến chỉ tồn tại trong tiến trình và các tiến trình con.

```powershell
$env:ConnectionStrings__DefaultConnection = [Net.NetworkCredential]::new('', (Read-Host 'Npgsql thử nghiệm' -AsSecureString)).Password
dotnet run --project MiniMart.Web --launch-profile https
```

Kiểm tra log khởi động và mở https://localhost:7013/. Trên Windows, mở terminal khác và chạy `dotnet run --project MiniMart.POS`, cấu hình URL trên. Dừng Web bằng Ctrl+C.

## Docker Linux cho Web

```powershell
docker build -t minimart-web:local .
```

Ảnh loại appsettings khỏi ngữ cảnh build. Nếu PostgreSQL chạy trên máy chủ Docker Desktop, nhập lại chuỗi với host `host.docker.internal` thay cho localhost trong container. Kiểm tra quyền mạng và TLS. Với DB từ xa dùng host của môi trường thử nghiệm. Sau khi xác nhận đích, chạy trong terminal đã đặt biến.

```powershell
docker run --rm -p 127.0.0.1:8080:8080 -e ConnectionStrings__DefaultConnection minimart-web:local
```

Truy cập http://localhost:8080/. Cấu hình này chỉ phục vụ thử nghiệm HTTP cục bộ. Container chưa có chứng chỉ HTTPS. Nếu bị chuyển hướng, kiểm tra cổng HTTPS và cấu hình proxy. POS chạy riêng trên Windows. Người có quyền quản lý Docker có thể đọc biến container. Sau khi dừng bằng Ctrl+C, xóa biến bằng `Remove-Item Env:ConnectionStrings__DefaultConnection`.
