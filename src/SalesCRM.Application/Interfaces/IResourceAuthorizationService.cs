namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Foundation for server-side agent-level resource, manager team isolation, and privilege authorization checks.
/// </summary>
public interface IResourceAuthorizationService
{
    bool CanAccessAssignedResource(Guid? assignedAgentId, Guid? assignedAgentManagerId);
    Task<bool> CanAccessAssignedResourceAsync(Guid? assignedAgentId, CancellationToken cancellationToken = default);
    bool CanAssignRole(string targetRoleName);
    bool CanAssignAgentToManager(Guid? targetManagerId);
}
