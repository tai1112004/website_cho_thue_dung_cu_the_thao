using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace SportsEquipmentBorrowing.Models.Entities;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? UserCode { get; set; }

    [MaxLength(100)]
    public string? Department { get; set; }

    [MaxLength(300)]
    public string? AvatarUrl { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<BorrowRequest> BorrowRequests { get; set; } = new List<BorrowRequest>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
