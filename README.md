# Website Quản lý Mượn Dụng cụ Thể thao (SportGear)

Hệ thống website hỗ trợ quản lý dụng cụ thể thao, số lượng tồn kho theo từng tình trạng, quy trình đăng ký mượn — phê duyệt — bàn giao — tiếp nhận trả, cảnh báo quá hạn tự động và thống kê báo cáo.

## Công nghệ sử dụng
- **Backend:** ASP.NET Core MVC (.NET 10 LTS)
- **ORM & Auth:** Entity Framework Core, ASP.NET Core Identity
- **Database:** Microsoft SQL Server 2022 (Docker)
- **Frontend:** HTML5, CSS3, JavaScript, Bootstrap 5, Chart.js, html5-qrcode
- **Tiện ích nâng cao:** ClosedXML (Excel), QuestPDF (PDF), QRCoder (QR Code), MailKit (SMTP Email)

## Tài khoản kiểm thử mặc định (Seed Data)
| Vai trò | Email | Mật khẩu | Cổng đăng nhập |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin@sports.local` | `Admin@123` | `/Admin/Account/Login` |
| **Staff** | `staff@sports.local` | `Staff@123` | `/Admin/Account/Login` |
| **User** | `user@sports.local` | `User@123` | `/Account/Login` |

## Chạy nhanh dự án
### Cách 1: Chạy bằng Docker (Full Stack)
```powershell
copy .env.example .env
docker compose up -d --build
```
Truy cập ứng dụng tại `http://localhost:8080`.

### Cách 2: Chạy môi trường Dev (.NET 10 SDK + Docker SQL Server)
```powershell
docker compose up -d sqlserver
dotnet run --project SportsEquipmentBorrowing/SportsEquipmentBorrowing.csproj --urls "http://localhost:5099"
```

## Tài liệu bàn giao
- [Cơ sở dữ liệu & Dữ liệu mẫu (`schema.sql`)](database/README.md)
- [Hướng dẫn cài đặt & vận hành](docs/setup-and-operations.md)
- [Hướng dẫn sử dụng theo vai trò](docs/user-guide.md)
- [Quy trình sao lưu & phục hồi](docs/backup-and-restore.md)
- [Sơ đồ ERD, Use Case & Quy trình nghiệp vụ](docs/erd-and-usecase.md)
