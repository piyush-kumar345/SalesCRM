namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Foundation for server-side agent-level resource and privilege authorization checks.
/// </summary>
public interface IResourceAuthorizationService
{
    bool CanAccessAssignedResource(Guid? assignedAgentId);
    bool CanAssignRole(string targetRoleName);
}
