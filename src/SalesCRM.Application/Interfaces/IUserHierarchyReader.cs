namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Read-only lookup for Manager-to-SalesAgent hierarchy checks.
/// </summary>
public interface IUserHierarchyReader
{
    Task<Guid?> GetAssignedAgentManagerIdAsync(Guid agentUserId, CancellationToken cancellationToken = default);
    Task<bool> IsValidActiveManagerAsync(Guid managerUserId, CancellationToken cancellationToken = default);
    Task<bool> IsSalesAgentAsync(Guid userId, CancellationToken cancellationToken = default);
}
