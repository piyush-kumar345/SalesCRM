using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;

namespace SalesCRM.Application.Services;

/// <summary>
/// Server-side authorization checks for agent-owned resources, manager team isolation, and role assignments.
/// </summary>
public sealed class ResourceAuthorizationService(
    ICurrentUserService currentUserService,
    IUserHierarchyReader userHierarchyReader) : IResourceAuthorizationService
{
    public bool CanAccessAssignedResource(Guid? assignedAgentId, Guid? assignedAgentManagerId)
    {
        if (!currentUserService.IsAuthenticated || currentUserService.UserId is null)
        {
            return false;
        }

        if (currentUserService.IsInRole(RoleNames.SuperAdmin))
        {
            return true;
        }

        if (currentUserService.IsInRole(RoleNames.Manager))
        {
            return assignedAgentId.HasValue &&
                   assignedAgentManagerId.HasValue &&
                   assignedAgentManagerId.Value == currentUserService.UserId.Value;
        }

        if (currentUserService.IsInRole(RoleNames.SalesAgent))
        {
            return assignedAgentId.HasValue && assignedAgentId.Value == currentUserService.UserId.Value;
        }

        return false;
    }

    public async Task<bool> CanAccessAssignedResourceAsync(
        Guid? assignedAgentId,
        CancellationToken cancellationToken = default)
    {
        if (!currentUserService.IsAuthenticated || currentUserService.UserId is null)
        {
            return false;
        }

        if (currentUserService.IsInRole(RoleNames.SuperAdmin))
        {
            return true;
        }

        if (currentUserService.IsInRole(RoleNames.SalesAgent))
        {
            return assignedAgentId.HasValue && assignedAgentId.Value == currentUserService.UserId.Value;
        }

        if (currentUserService.IsInRole(RoleNames.Manager))
        {
            if (!assignedAgentId.HasValue)
            {
                return false;
            }

            var agentManagerId = await userHierarchyReader.GetAssignedAgentManagerIdAsync(
                assignedAgentId.Value,
                cancellationToken);

            return agentManagerId.HasValue && agentManagerId.Value == currentUserService.UserId.Value;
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

    public bool CanAssignAgentToManager(Guid? targetManagerId)
    {
        if (!currentUserService.IsAuthenticated || currentUserService.UserId is null)
        {
            return false;
        }

        if (currentUserService.IsInRole(RoleNames.SuperAdmin))
        {
            return true;
        }

        if (currentUserService.IsInRole(RoleNames.Manager))
        {
            // A Manager may only assign a SalesAgent to their own team, never to another Manager.
            return targetManagerId.HasValue && targetManagerId.Value == currentUserService.UserId.Value;
        }

        // SalesAgents can never modify their own or any other agent's ManagerId.
        return false;
    }
}
