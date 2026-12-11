using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;

namespace SportsEquipmentBorrowing.Services;

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _context;

    public AuditService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task LogAsync(string actorId, string action, string entityName, string? entityId = null, string? details = null)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            ActorId = actorId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
    }
}
