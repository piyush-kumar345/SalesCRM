using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;

namespace SalesCRM.Application.Services;

/// <summary>
/// Server-side foundation for checking agent-owned resource access and role-assignment privileges.
/// </summary>
public sealed class ResourceAuthorizationService(ICurrentUserService currentUserService)
    : IResourceAuthorizationService
{
    public bool CanAccessAssignedResource(Guid? assignedAgentId)
    {
        if (!currentUserService.IsAuthenticated || currentUserService.UserId is null)
        {
            return false;
        }

        if (currentUserService.IsInRole(RoleNames.SuperAdmin) ||
            currentUserService.IsInRole(RoleNames.Manager))
        {
            return true;
        }

        if (currentUserService.IsInRole(RoleNames.SalesAgent))
        {
            return assignedAgentId.HasValue && assignedAgentId.Value == currentUserService.UserId.Value;
        }

        return false;
    }

    public bool CanAssignRole(string targetRoleName)
    {
        if (!currentUserService.IsAuthenticated || string.IsNullOrWhiteSpace(targetRoleName))
        {
            return false;
        }

        if (currentUserService.IsInRole(RoleNames.SuperAdmin))
        {
            return targetRoleName is RoleNames.SuperAdmin or RoleNames.Manager or RoleNames.SalesAgent;
        }

        if (currentUserService.IsInRole(RoleNames.Manager))
        {
            // Managers can only manage/assign SalesAgent accounts and never SuperAdmin or Manager privileges.
            return string.Equals(targetRoleName, RoleNames.SalesAgent, StringComparison.Ordinal);
        }

        return false;
    }
}
