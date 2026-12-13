using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Entities;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.Infrastructure.Services;

/// <summary>
/// Persists immutable audit log records to SQL Server.
/// </summary>
public sealed class AuditLogService(AppDbContext dbContext) : IAuditLogService
{
    public async Task LogAsync(
        Guid? userId,
        string action,
        string entityName,
        string? entityId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var entry = new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = ipAddress,
            CreatedAt = DateTime.UtcNow
        };

        dbContext.AuditLogs.Add(entry);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
