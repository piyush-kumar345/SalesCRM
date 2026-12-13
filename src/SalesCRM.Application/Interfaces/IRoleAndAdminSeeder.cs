namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Idempotently seeds application roles and configured initial administrative accounts.
/// </summary>
public interface IRoleAndAdminSeeder
{
    Task SeedAsync(bool requireAdminsWhenMissing = false, CancellationToken cancellationToken = default);
}
