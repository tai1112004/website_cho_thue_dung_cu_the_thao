using System.ComponentModel.DataAnnotations;

namespace SportsEquipmentBorrowing.Models.Entities;

public class BorrowDetail
{
    public int Id { get; set; }

    public int BorrowRequestId { get; set; }
    public BorrowRequest? BorrowRequest { get; set; }

    public int EquipmentId { get; set; }
    public Equipment? Equipment { get; set; }

    public int RequestedQuantity { get; set; }

    [MaxLength(300)]
    public string? ConditionBefore { get; set; }

    public ICollection<ReturnRecord> ReturnRecords { get; set; } = new List<ReturnRecord>();
}
