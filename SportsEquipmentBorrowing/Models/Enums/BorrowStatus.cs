namespace SportsEquipmentBorrowing.Models.Enums;

public enum BorrowStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3,
    ExpiredPickup = 4,
    Borrowed = 5,
    Overdue = 6,
    Returned = 7,
    ReturnedWithIssue = 8
}
