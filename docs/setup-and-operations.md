# Hướng dẫn Cài đặt & Vận hành Hệ thống

## 1. Yêu cầu môi trường
- **Chạy bằng Docker (khuyến nghị khi deploy):** Docker Desktop / Docker Engine + Docker Compose.
- **Chạy phát triển (Dev):** .NET 10 SDK (`10.0.x`), Docker Desktop (cho SQL Server 2022).

## 2. Cấu hình biến môi trường
Sao chép `.env.example` thành `.env` tại thư mục gốc và đặt mật khẩu SQL Server mạnh:
```env
SA_PASSWORD=SportsEquip@2026!Strong
```

## 3. Cấu hình gửi Email tự động (SMTP)
Mở `SportsEquipmentBorrowing/appsettings.json` (hoặc truyền qua biến môi trường Docker `Smtp__Enabled=true`, `Smtp__Username=...`, `Smtp__Password=...`):
```json
"Smtp": {
  "Enabled": true,
  "Host": "smtp.gmail.com",
  "Port": 587,
  "Username": "your-email@gmail.com",
  "Password": "your-app-password",
  "FromEmail": "your-email@gmail.com",
  "FromName": "SportGear - Quản lý Dụng cụ Thể thao"
}
```
Khi `Enabled = false`, hệ thống vẫn tạo thông báo trong website bình thường và bỏ qua bước gửi email.

## 4. Vận hành & Kiểm tra dịch vụ chạy nền
- `BorrowMonitoringBackgroundService` tự động chạy mỗi **15 phút** để:
  1. Hủy giữ chỗ các phiếu `Approved` quá ngày hẹn không đến nhận (`ExpiredPickup`).
  2. Chuyển các phiếu `Borrowed` quá hạn trả sang `Overdue` và gửi thông báo + email (chống trùng bằng `IsOverdueNotified`).
  3. Nhắc sắp đến hạn trước 1 ngày (`IsDueSoonNotified`).
- Khoá tài khoản vi phạm: Admin thao tác tại `/Admin/Users`, hệ thống cập nhật `IsActive = false` và làm mới `SecurityStamp` để vô hiệu hóa cookie hiện hành trong vòng 1 phút.
