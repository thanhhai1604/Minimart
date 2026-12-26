# Chiến lược kiểm thử

Từ gốc repo, dùng Node.js 24 như CI. Cài dependency trong tests bằng lockfile.

```powershell
npm.cmd ci --prefix tests --ignore-scripts
npm.cmd test --prefix tests
node tests/IndexedDB.cjs
node testsssss/BanHang.test.cjs
```

| Phạm vi | Mã kiểm thử | Cách chạy |
| --- | --- | --- |
| Bán hàng, thanh toán, giao diện | [BanHang](../../tests/BanHang.test.cjs), [Payments](../../tests/Payments.cjs), [CheckoutUI](../../tests/CheckoutUI.cjs) | npm test |
| Điểm tích lũy | [points](../../tests/points.cjs) đọc ThanhToanPOS.sql trong PGlite tạm trong bộ nhớ | npm test |
| Lưu cục bộ | [IndexedDB](../../tests/IndexedDB.cjs) dùng fake-indexeddb | Node riêng |
| Bán hàng ở thư mục thứ hai | [BanHang](../../testsssss/BanHang.test.cjs) | Node riêng |

## Khoảng trống kiểm thử

Hai script chạy được bằng Node nhưng báo lỗi cục bộ trên Node 26.13.1. CI hiện loại hai script này. Chạy lại riêng sau khi đối chiếu mã giả lập với mã giao diện.

- `node tests/Wallet.cjs` báo `ReferenceError: amounts is not defined`.
- `node testsssss/Payments.cjs` báo `TypeError: local is not a function`.

Build không xác minh giao diện thật, WebView2, đồng bộ khi mất mạng hoặc PostgreSQL từ xa. Kiểm thử thủ công trên Windows với DB thử nghiệm riêng theo [cảnh báo seeding](../deployment/README.md). Không có dự án test .NET trong solution.

## Mẫu test case và bằng chứng

| Mã | Yêu cầu | Điều kiện và dữ liệu | Các bước | Mong đợi | Thực tế | Kết luận |
| --- | --- | --- | --- | --- | --- | --- |
| [TC-…] | [FR-…] | […] | […] | […] | [chưa ghi] | [chưa đánh giá] |

- [ ] Ghi commit, thời gian, người chạy, hệ điều hành và phiên bản công cụ.
- [ ] Đính kèm lệnh, mã thoát, liên kết Actions hoặc ảnh đã che dữ liệu nhạy cảm.
- [ ] Ghi lỗi, bước tái hiện, phạm vi chưa chạy và kết quả kiểm thử lại nếu có.
