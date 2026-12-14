using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;

namespace SalesCRM.IntegrationTests.TestHelpers;

/// <summary>
/// Test-only controller registered in IntegrationTests to exercise real ASP.NET Core authorization policies over HTTP.
/// </summary>
[ApiController]
[Route("api/v1/test-policies")]
public sealed class PolicyProbeController(IResourceAuthorizationService resourceAuthorizationService) : ControllerBase
{
    [HttpGet("super-admin")]
    [Authorize(Policy = PolicyNames.SuperAdminOnly)]
    public IActionResult SuperAdminOnly() => Ok();

    [HttpGet("admin-access")]
    [Authorize(Policy = PolicyNames.AdminAccess)]
    public IActionResult AdminAccess() => Ok();

    [HttpGet("manager-or-super-admin")]
    [Authorize(Policy = PolicyNames.ManagerOrSuperAdmin)]
    public IActionResult ManagerOrSuperAdmin() => Ok();

    [HttpGet("sales-agent")]
    [Authorize(Policy = PolicyNames.SalesAgentAccess)]
    public IActionResult SalesAgentAccess() => Ok();

    [HttpGet("agent-resource")]
    [Authorize(Policy = PolicyNames.RequireAuthenticatedUser)]
    public async Task<IActionResult> AgentResource(
        [FromQuery] Guid? assignedAgentId,
        CancellationToken cancellationToken)
    {
        if (!await resourceAuthorizationService.CanAccessAssignedResourceAsync(assignedAgentId, cancellationToken))
        {
            return Forbid();
        }

        return Ok();
    }

    [HttpPost("assign-agent-manager")]
    [Authorize(Policy = PolicyNames.RequireAuthenticatedUser)]
    public IActionResult AssignAgentToManager([FromQuery] Guid? targetManagerId)
    {
        if (!resourceAuthorizationService.CanAssignAgentToManager(targetManagerId))
        {
            return Forbid();
        }

        return Ok();
    }

    [HttpPost("assign-role")]
    [Authorize(Policy = PolicyNames.AdminAccess)]
    public IActionResult AssignRole([FromQuery] string targetRole)
    {
        if (!resourceAuthorizationService.CanAssignRole(targetRole))
        {
            return Forbid();
        }

        return Ok();
    }
}
