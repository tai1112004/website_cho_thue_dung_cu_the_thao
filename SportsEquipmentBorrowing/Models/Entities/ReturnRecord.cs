using System.ComponentModel.DataAnnotations;

namespace SportsEquipmentBorrowing.Models.Entities;

public class ReturnRecord
{
    public int Id { get; set; }

    public int BorrowDetailId { get; set; }
    public BorrowDetail? BorrowDetail { get; set; }

    [Required]
    public string ReceivedById { get; set; } = string.Empty;
    public ApplicationUser? ReceivedBy { get; set; }

    public int ReturnedGoodQty { get; set; }
    public int DamagedQty { get; set; }
    public int LostQty { get; set; }

    public bool IsLate { get; set; }

    [MaxLength(300)]
    public string? ConditionAfter { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime ReturnedAt { get; set; } = DateTime.UtcNow;
}
