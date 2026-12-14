namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Seeds a temporary SalesAgent test account strictly in Development when explicitly enabled.
/// </summary>
public interface IDevTestAgentSeeder
{
    Task SeedAsync(bool isDevelopmentEnvironment, CancellationToken cancellationToken = default);
}
