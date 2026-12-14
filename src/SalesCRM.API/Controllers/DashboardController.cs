using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SalesCRM.API.Extensions;
using SalesCRM.Application.DTOs.Dashboard;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;

namespace SalesCRM.API.Controllers;

/// <summary>
/// Role-isolated live dashboard endpoints backed by SQL Server aggregations.
/// </summary>
[ApiController]
[Route("api/v1/dashboard")]
[EnableRateLimiting(RateLimitingExtensions.DashboardPolicy)]
public sealed class DashboardController(
    IDashboardService dashboardService,
    ICurrentUserService currentUserService) : ControllerBase
{
    [HttpGet("overview")]
    [Authorize(Policy = PolicyNames.RequireAuthenticatedUser)]
    [ProducesResponseType(typeof(DashboardOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<DashboardOverviewResponse>> GetOverview(
        [FromQuery] string? range,
        CancellationToken cancellationToken)
    {
        if (!DashboardDateRangeHelper.TryParse(range, out var parsedRange))
        {
            return BadRequest(CreateInvalidRangeProblem(range));
        }

        var overview = await dashboardService.GetOverviewForCurrentUserAsync(parsedRange, cancellationToken);
        return Ok(overview);
    }

    [HttpGet("superadmin")]
    [Authorize(Policy = PolicyNames.SuperAdminOnly)]
    [ProducesResponseType(typeof(DashboardOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DashboardOverviewResponse>> GetSuperAdminDashboard(
        [FromQuery] string? range,
        CancellationToken cancellationToken)
    {
        if (!DashboardDateRangeHelper.TryParse(range, out var parsedRange))
        {
            return BadRequest(CreateInvalidRangeProblem(range));
        }

        var overview = await dashboardService.GetSuperAdminOverviewAsync(parsedRange, cancellationToken);
        return Ok(overview);
    }

    [HttpGet("manager")]
    [Authorize(Policy = PolicyNames.ManagerOnly)]
    [ProducesResponseType(typeof(DashboardOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DashboardOverviewResponse>> GetManagerDashboard(
        [FromQuery] string? range,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return Unauthorized();
        }

        if (!DashboardDateRangeHelper.TryParse(range, out var parsedRange))
        {
            return BadRequest(CreateInvalidRangeProblem(range));
        }

        var overview = await dashboardService.GetManagerOverviewAsync(
            currentUserService.UserId.Value,
            parsedRange,
            cancellationToken);
        return Ok(overview);
    }

    [HttpGet("sales-agent")]
    [Authorize(Policy = PolicyNames.SalesAgentAccess)]
    [ProducesResponseType(typeof(DashboardOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DashboardOverviewResponse>> GetSalesAgentDashboard(
        [FromQuery] string? range,
        CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return Unauthorized();
        }

        if (!DashboardDateRangeHelper.TryParse(range, out var parsedRange))
        {
            return BadRequest(CreateInvalidRangeProblem(range));
        }

        var overview = await dashboardService.GetSalesAgentOverviewAsync(
            currentUserService.UserId.Value,
            parsedRange,
            cancellationToken);
        return Ok(overview);
    }

    private static ValidationProblemDetails CreateInvalidRangeProblem(string? invalidRange)
    {
        return new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            ["range"] = ["Supported values are: last7Days, last30Days, last90Days, currentYear."]
        })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid query parameter",
            Detail = $"The range value '{invalidRange}' is not supported."
        };
    }
}
