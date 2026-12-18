using POS.Web.Data;
using POS.Web.Models.Entities;

namespace POS.Web.Services.Audit;

public interface IAuditService
{
    Task LogAsync(
        string userId,
        string action,
        string entityName,
        string? entityId = null,
        string? oldValue = null,
        string? newValue = null);
}

public class AuditService(ApplicationDbContext db) : IAuditService
{
    public async Task LogAsync(
        string userId,
        string action,
        string entityName,
        string? entityId = null,
        string? oldValue = null,
        string? newValue = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValue = oldValue,
            NewValue = newValue,
        });
        await db.SaveChangesAsync();
    }
}
