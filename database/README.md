# Cơ sở dữ liệu & Dữ liệu mẫu (SQL Server)

Thư mục này chứa script khởi tạo cơ sở dữ liệu phục vụ bàn giao đồ án:
- `schema.sql`: Script T-SQL đầy đủ (tạo bảng, khóa chính/khóa ngoại, index, check constraint) được sinh trực tiếp từ EF Core Migrations (`--idempotent`).

## Cách 1: Tạo CSDL từ `schema.sql` + Tự động Seed dữ liệu mẫu
1. Mở **SQL Server Management Studio (SSMS)**, tạo database mới tên `SportsEquipmentBorrowingDb`.
2. Mở file `database/schema.sql` và bấm **Execute (F5)** để tạo toàn bộ cấu trúc bảng.
3. Chạy ứng dụng (`dotnet run` hoặc `docker compose up -d`), lớp [DbInitializer.cs](../SportsEquipmentBorrowing/Data/DbInitializer.cs) sẽ tự động kiểm tra và nạp sẵn dữ liệu mẫu:
   - **3 vai trò & tài khoản kiểm thử:**
     - Admin: `admin@sports.local` / `Admin@123`
     - Staff: `staff@sports.local` / `Staff@123`
     - User: `user@sports.local` / `User@123`
   - **4 danh mục & 5 dụng cụ thể thao mẫu** (đã phân bổ sẵn số lượng khả dụng, hỏng, bảo trì, thất lạc).

## Cách 2: Phục hồi nhanh từ file Backup (`.bak`)
Nếu bạn có file `SportsEquipmentBorrowingDb.bak` (tạo từ `.\scripts\backup.ps1`):
- **Trong SSMS:** Chuột phải vào *Databases* → *Restore Database...* → chọn *Device* → trỏ tới file `.bak`.
- **Hoặc dùng script với Docker:**
  ```powershell
  .\scripts\restore.ps1 -BackupFolder ".\backups\<ten_thu_muc_backup>"
  ```
