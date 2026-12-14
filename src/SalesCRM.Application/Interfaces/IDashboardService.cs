using SalesCRM.Application.DTOs.Dashboard;

namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Computes role-scoped live dashboard statistics directly from SQL Server records.
/// </summary>
public interface IDashboardService
{
    Task<DashboardOverviewResponse> GetOverviewForCurrentUserAsync(
        DashboardDateRange range,
        CancellationToken cancellationToken = default);

    Task<DashboardOverviewResponse> GetSuperAdminOverviewAsync(
        DashboardDateRange range,
        CancellationToken cancellationToken = default);

    Task<DashboardOverviewResponse> GetManagerOverviewAsync(
        Guid managerUserId,
        DashboardDateRange range,
        CancellationToken cancellationToken = default);

    Task<DashboardOverviewResponse> GetSalesAgentOverviewAsync(
        Guid agentUserId,
        DashboardDateRange range,
        CancellationToken cancellationToken = default);
}
