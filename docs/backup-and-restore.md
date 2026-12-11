# Quy trình Sao lưu & Phục hồi Hệ thống

Hệ thống yêu cầu sao lưu đồng bộ cả **3 thành phần**:
1. Cơ sở dữ liệu SQL Server (`SportsEquipmentBorrowingDb.bak`)
2. Thư mục ảnh upload của dụng cụ và avatar (`SportsEquipmentBorrowing/wwwroot/uploads/`)
3. Mã nguồn & file cấu hình (quản lý trên GitHub + `.env`)

---

## 1. Sao lưu tự động bằng Script
Chạy lệnh sau tại thư mục gốc dự án (khi container `sports_equipment_sqlserver` đang chạy):
```powershell
.\scripts\backup.ps1
```
Script sẽ tạo thư mục `./backups/<yyyyMMdd_HHmmss>/` chứa:
- `SportsEquipmentBorrowingDb.bak` (Full backup SQL Server)
- `uploads.zip` (Toàn bộ ảnh dụng cụ & avatar người dùng)

---

## 2. Phục hồi hệ thống bằng Script
Khi cần phục hồi về một bản sao lưu cụ thể:
```powershell
.\scripts\restore.ps1 -BackupFolder ".\backups\20261210_115914"
```
Script sẽ:
1. Chuyển DB về chế độ `SINGLE_USER` để ngắt kết nối cũ, thực hiện `RESTORE DATABASE ... WITH REPLACE`, sau đó mở lại `MULTI_USER`.
2. Giải nén `uploads.zip` đè vào `SportsEquipmentBorrowing/wwwroot/uploads/`.

---

## 3. Sao lưu mã nguồn
```powershell
git add .
git commit -m "Backup source code"
git push origin main
```
*(Lưu ý: File `.env` và thư mục `backups/` đã được loại trừ trong `.gitignore` để bảo mật mật khẩu và tránh làm nặng repository).*
