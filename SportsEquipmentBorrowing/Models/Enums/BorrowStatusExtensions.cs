namespace SportsEquipmentBorrowing.Models.Enums;

public static class BorrowStatusExtensions
{
    public static (string Label, string BadgeClass) ToBadge(this BorrowStatus status) => status switch
    {
        BorrowStatus.Pending => ("Chờ duyệt", "bg-warning-subtle text-warning-emphasis border border-warning-subtle"),
        BorrowStatus.Approved => ("Đã duyệt (Chờ nhận)", "bg-info-subtle text-info-emphasis border border-info-subtle"),
        BorrowStatus.Rejected => ("Từ chối", "bg-danger-subtle text-danger"),
        BorrowStatus.Cancelled => ("Đã hủy", "bg-secondary-subtle text-secondary"),
        BorrowStatus.ExpiredPickup => ("Quá hạn nhận", "bg-secondary-subtle text-dark"),
        BorrowStatus.Borrowed => ("Đang mượn", "bg-primary-subtle text-primary"),
        BorrowStatus.Overdue => ("Quá hạn trả", "bg-danger text-white"),
        BorrowStatus.Returned => ("Đã trả đủ", "bg-success-subtle text-success"),
        BorrowStatus.ReturnedWithIssue => ("Đã trả (Có sự cố/Muộn)", "bg-warning text-dark"),
        _ => (status.ToString(), "bg-light text-dark")
    };
}
