using System.ComponentModel.DataAnnotations;

namespace SportsEquipmentBorrowing.Models.Entities;

public class AuditLog
{
    public int Id { get; set; }

    [Required]
    public string ActorId { get; set; } = string.Empty;
    public ApplicationUser? Actor { get; set; }

    [Required]
    [MaxLength(100)]
    public string Action { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string EntityName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? EntityId { get; set; }

    [MaxLength(2000)]
    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
