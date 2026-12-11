namespace SportsEquipmentBorrowing.Services;

public interface IAuditService
{
    Task LogAsync(string actorId, string action, string entityName, string? entityId = null, string? details = null);
}
