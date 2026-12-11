# Sơ đồ ERD, Use Case & Quy trình Nghiệp vụ

## 1. Sơ đồ Thực thể Kết hợp (ERD)

```mermaid
erDiagram
    ApplicationUser ||--o{ BorrowRequest : "creates"
    ApplicationUser ||--o{ Notification : "receives"
    ApplicationUser ||--o{ AuditLog : "performs"
    Category ||--o{ Equipment : "contains"
    BorrowRequest ||--|{ BorrowDetail : "has"
    Equipment ||--o{ BorrowDetail : "referenced_in"
    BorrowDetail ||--o{ ReturnRecord : "recorded_in"
    BorrowRequest ||--o{ Notification : "triggers"

    ApplicationUser {
        string Id PK
        string FullName
        string UserCode UK
        string Email UK
        string Department
        string AvatarUrl
        bool IsActive
    }

    Category {
        int Id PK
        string Name
        string Description
        bool IsActive
    }

    Equipment {
        int Id PK
        int CategoryId FK
        string Code UK
        string Name
        string ImageUrl
        int TotalQuantity
        int AvailableQuantity
        int ReservedQuantity
        int BorrowedQuantity
        int DamagedQuantity
        int MaintenanceQuantity
        int LostQuantity
        bytes RowVersion
    }

    BorrowRequest {
        int Id PK
        string RequestCode UK
        string UserId FK
        date BorrowDate
        date ExpectedReturnDate
        datetime ActualReturnDate
        enum Status
        string ApprovedById FK
        string HandoverById FK
        bool IsDueSoonNotified
        bool IsOverdueNotified
    }

    BorrowDetail {
        int Id PK
        int BorrowRequestId FK
        int EquipmentId FK
        int RequestedQuantity
        string ConditionBefore
    }

    ReturnRecord {
        int Id PK
        int BorrowDetailId FK
        string ReceivedById FK
        int ReturnedGoodQty
        int DamagedQty
        int LostQty
        bool IsLate
        string ConditionAfter
        datetime ReturnedAt
    }

    Notification {
        int Id PK
        string UserId FK
        int BorrowRequestId FK
        string Title
        enum Type
        bool IsRead
    }

    AuditLog {
        int Id PK
        string ActorId FK
        string Action
        string EntityName
        string EntityId
        datetime CreatedAt
    }
```

## 2. Lưu đồ Quy trình Nghiệp vụ Mượn - Trả

```mermaid
flowchart TD
    A["Người dùng tìm kiếm & chọn dụng cụ"] --> B{"Số lượng <= Khả dụng?"}
    B -- Không --> A
    B -- Có --> C["Gửi yêu cầu mượn (Pending)"]
    C --> D{"Nhân viên xét duyệt"}
    D -- Từ chối --> E["Từ chối (Rejected)"]
    D -- Duyệt --> F["Giữ chỗ: Available -> Reserved (Approved)"]
    F --> G{"Đến nhận đúng hạn?"}
    G -- Không --> H["Quá hạn nhận (ExpiredPickup) -> Hoàn Available"]
    G -- Có --> I["Bàn giao: Reserved -> Borrowed"]
    I --> J{"Quá hạn trả?"}
    J -- Có --> K["BackgroundService đánh dấu Overdue + Gửi nhắc"]
    J -- Không --> L["Tiếp nhận trả dụng cụ"]
    K --> L
    L --> M["Cập nhật tồn kho: Tốt->Available / Hỏng->Damaged / Mất->Lost"]
    M --> N["Thống kê & Báo cáo Dashboard / Excel / PDF"]
```
