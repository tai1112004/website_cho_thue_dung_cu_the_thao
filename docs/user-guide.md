# Hướng dẫn Sử dụng Hệ thống (Theo từng vai trò)

## 1. Phân hệ Người dùng (`User`)
1. **Đăng ký / Đăng nhập:** Truy cập `/Account/Register` để tạo tài khoản mới hoặc `/Account/Login` để đăng nhập.
2. **Hồ sơ cá nhân:** Vào menu tên tài khoản → **Thông tin cá nhân** (`/Account/Profile`) để cập nhật họ tên, mã SV/NV, khoa/phòng, số điện thoại, avatar hoặc **Đổi mật khẩu**.
3. **Tra cứu & Gửi yêu cầu mượn:**
   - Vào **Dụng cụ thể thao** (`/Equipments`), tìm kiếm theo tên/mã hoặc lọc theo danh mục & tình trạng.
   - Bấm **Xem chi tiết** → **Đăng ký mượn**, chọn số lượng (≤ số lượng khả dụng), ngày mượn, ngày dự kiến trả và mục đích.
4. **Theo dõi & Mã QR:**
   - Vào **Phiếu mượn của tôi** (`/BorrowRequests/MyRequests`) để xem trạng thái, hủy phiếu (khi còn `Chờ duyệt` hoặc `Đã duyệt`), và mở mã **QR** để xuất trình khi nhận/trả dụng cụ.
   - Bấm biểu tượng **Chuông thông báo** để xem thông báo duyệt đơn, nhắc hạn hoặc quá hạn.

## 2. Phân hệ Nhân viên quản lý (`Staff`)
Đăng nhập tại cổng nội bộ **`/Admin/Account/Login`**:
1. **Quản lý Danh mục & Dụng cụ:** Thêm/sửa danh mục, dụng cụ, upload ảnh và cập nhật số lượng bảo trì/hỏng/mất.
2. **Xử lý Phiếu mượn (`/Admin/BorrowRequests`):**
   - **Duyệt / Từ chối:** Khi duyệt, hệ thống tự động trừ `Khả dụng` sang `Giữ chỗ` trong Transaction.
   - **Bàn giao:** Ghi nhận tình trạng trước khi giao (`ConditionBefore`), chuyển sang `Đang mượn`.
   - **Tiếp nhận trả:** Kiểm tra tình trạng thực tế, nhập số lượng **Trả tốt / Hư hỏng / Thất lạc**, hỗ trợ trả từng phần hoặc trả đủ.
3. **Quét mã QR (`/Admin/BorrowRequests/ScanQr`):** Dùng webcam hoặc nhập mã phiếu để mở nhanh màn hình bàn giao/trả.
4. **Theo dõi Quá hạn (`/Admin/BorrowRequests/Overdue`):** Xem danh sách người mượn quá hạn kèm thông tin liên hệ.

## 3. Phân hệ Quản trị (`Admin`)
Bao gồm toàn bộ quyền của `Staff`, cộng thêm:
1. **Quản lý Tài khoản (`/Admin/Users`):** Tạo tài khoản nội bộ, đổi vai trò (`Admin`/`Staff`/`User`), khóa/mở khóa tài khoản.
2. **Nhật ký thao tác (`/Admin/AuditLogs`):** Tra cứu toàn bộ lịch sử thao tác của Staff/Admin.
3. **Thống kê & Xuất báo cáo (`/Admin/Dashboard`):** Xem biểu đồ theo ngày/tháng/năm và xuất báo cáo **Excel (`.xlsx`)** / **PDF (`.pdf`)**.
