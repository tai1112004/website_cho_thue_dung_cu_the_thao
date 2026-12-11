namespace SportsEquipmentBorrowing.Models.ViewModels.Admin;

public class TopBorrowerItem
{
    public string FullName { get; set; } = string.Empty;
    public string? UserCode { get; set; }
    public string? Department { get; set; }
    public int TotalRequests { get; set; }
    public int TotalBorrowedQuantity { get; set; }
}

public class ViolationUserItem
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? UserCode { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; }
    public int CurrentOverdueCount { get; set; }
    public int LateCount { get; set; }
    public int DamagedQty { get; set; }
    public int LostQty { get; set; }
}

public class DashboardViewModel
{
    public string Period { get; set; } = "month";

    public int TotalEquipmentTypes { get; set; }
    public int TotalQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int BorrowedQuantity { get; set; }
    public int MaintenanceQuantity { get; set; }
    public int DamagedQuantity { get; set; }
    public int LostQuantity { get; set; }

    public int PendingRequestsCount { get; set; }
    public int OverdueRequestsCount { get; set; }

    public int TotalUsersCount { get; set; }
    public int ActiveUsersCount { get; set; }
    public int LockedUsersCount { get; set; }
    public int BorrowingUsersCount { get; set; }
    public int OverdueUsersCount { get; set; }

    public List<string> TrendLabels { get; set; } = new();
    public List<int> TrendCounts { get; set; } = new();

    public List<string> TopEquipmentLabels { get; set; } = new();
    public List<int> TopEquipmentCounts { get; set; } = new();

    public List<TopBorrowerItem> TopBorrowers { get; set; } = new();
    public List<ViolationUserItem> ViolationUsers { get; set; } = new();
}
