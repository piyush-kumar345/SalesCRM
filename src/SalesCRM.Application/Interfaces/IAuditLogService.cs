namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Persists security and business audit events without logging sensitive credentials or tokens.
/// </summary>
public interface IAuditLogService
{
    Task LogAsync(
        Guid? userId,
        string action,
        string entityName,
        string? entityId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
