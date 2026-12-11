using System.ComponentModel.DataAnnotations;
using SportsEquipmentBorrowing.Models.Enums;

namespace SportsEquipmentBorrowing.Models.Entities;

public class BorrowRequest
{
    public int Id { get; set; }

    [Required]
    [MaxLength(40)]
    public string RequestCode { get; set; } = string.Empty;

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    public DateTime BorrowDate { get; set; }
    public DateTime ExpectedReturnDate { get; set; }
    public DateTime? ActualReturnDate { get; set; }

    public BorrowStatus Status { get; set; } = BorrowStatus.Pending;

    [MaxLength(500)]
    public string? Purpose { get; set; }

    [MaxLength(500)]
    public string? RejectReason { get; set; }

    public string? ApprovedById { get; set; }
    public ApplicationUser? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }

    public string? HandoverById { get; set; }
    public ApplicationUser? HandoverBy { get; set; }
    public DateTime? HandoverAt { get; set; }

    public bool IsDueSoonNotified { get; set; }
    public bool IsOverdueNotified { get; set; }

    public DateTime? RequestedExtensionDate { get; set; }

    [MaxLength(500)]
    public string? ExtensionReason { get; set; }

    public ExtensionStatus ExtensionStatus { get; set; } = ExtensionStatus.None;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<BorrowDetail> BorrowDetails { get; set; } = new List<BorrowDetail>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
