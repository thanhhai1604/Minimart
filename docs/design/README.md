# Hồ sơ thiết kế

Web nhận yêu cầu qua MVC và API POS. Web đăng ký MiniMartDbContext với Npgsql và POSDongBoService trong [Program.cs](../../MiniMart.Web/Program.cs). WinForms khởi tạo [MainForm](../../MiniMart.POS/MainForm.cs) và dùng WebView2. Đối chiếu mã với schema thử nghiệm trước khi chốt quan hệ dữ liệu.

| Tài liệu cần bổ sung | Nội dung đối chiếu | Bằng chứng |
| --- | --- | --- |
| Kiến trúc | Trình duyệt, POS Windows, Web, PostgreSQL, ranh giới máy và giao thức | [chưa có sơ đồ] |
| ERD | Đối chiếu Models, [DbContext](../../MiniMart.Web/Data/MiniMartDbContext.cs), PK, FK, lực lượng quan hệ và ràng buộc thực tế | [chưa có] |
| DFD | Sơ đồ ngữ cảnh và mức 1, luồng đơn hàng, thanh toán, kho cục bộ và đồng bộ | [chưa có] |
| UML | Use case theo vai trò, class diagram và sequence diagram cho một luồng đã kiểm tra | [chưa có] |

Mỗi sơ đồ cần có tệp nguồn chỉnh sửa được, bản xuất dễ đọc, phiên bản commit, mã yêu cầu liên quan và ghi chú những điểm chưa xác minh.
