using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Infrastructure.Identity.Options;

namespace SalesCRM.Infrastructure.Persistence.Seed;

/// <summary>
/// Seeds one temporary SalesAgent test account strictly in Development without touching production seeding or admin accounts.
/// </summary>
public sealed class DevTestAgentSeeder(
    UserManager<ApplicationUser> userManager,
    RoleManager<Role> roleManager,
    IUserHierarchyReader userHierarchyReader,
    IOptions<DevSeedingOptions> devSeedingOptions,
    IAuditLogService auditLogService,
    ILogger<DevTestAgentSeeder> logger) : IDevTestAgentSeeder
{
    public async Task SeedAsync(
        bool isDevelopmentEnvironment,
        CancellationToken cancellationToken = default)
    {
        // Hard environment boundary: never execute outside Development even if configuration keys exist.
        if (!isDevelopmentEnvironment)
        {
            return;
        }

        var config = devSeedingOptions.Value.SalesAgent;
        if (config is null || !config.Enabled)
        {
            return;
        }

        ValidateConfig(config);

        if (!await roleManager.RoleExistsAsync(RoleNames.SalesAgent))
        {
            throw new InvalidOperationException("Required SalesAgent role does not exist.");
        }

        var agentEmail = config.Email!.Trim();
        var existingUser = await userManager.FindByEmailAsync(agentEmail);
        if (existingUser is not null)
        {
            // Preserve existing account safely without resetting password, role, or ManagerId.
            logger.LogInformation("Development test SalesAgent account already exists; skipping modification.");
            return;
        }

        var managerEmail = config.ManagerEmail!.Trim();
        var managerUser = await userManager.FindByEmailAsync(managerEmail);
        if (managerUser is null || !await userHierarchyReader.IsValidActiveManagerAsync(managerUser.Id, cancellationToken))
        {
            throw new InvalidOperationException(
                "Configured DevSeeding:SalesAgent:ManagerEmail does not reference an active Manager account.");
        }

        var agentUser = new ApplicationUser
        {
            FullName = config.FullName!.Trim(),
            Email = agentEmail,
            UserName = agentEmail,
            EmailConfirmed = true,
            IsActive = true,
            ManagerId = managerUser.Id,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await userManager.CreateAsync(agentUser, config.Password!);
        if (!createResult.Succeeded)
        {
            var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed Development SalesAgent account: {errors}");
        }

        var roleResult = await userManager.AddToRoleAsync(agentUser, RoleNames.SalesAgent);
        if (!roleResult.Succeeded)
        {
            var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign SalesAgent role: {errors}");
        }

        await auditLogService.LogAsync(
            agentUser.Id,
            "DevTestAgentSeeded",
            nameof(ApplicationUser),
            agentUser.Id.ToString(),
            null,
            $"{{\"role\":\"{RoleNames.SalesAgent}\",\"managerId\":\"{managerUser.Id}\"}}",
            null,
            cancellationToken);

        logger.LogInformation(
            "Seeded temporary Development SalesAgent account assigned to Manager {ManagerId}.",
            managerUser.Id);
    }

    private static void ValidateConfig(DevSalesAgentSeedOptions config)
    {
        if (string.IsNullOrWhiteSpace(config.FullName))
        {
            throw new InvalidOperationException("DevSeeding:SalesAgent:FullName is required.");
        }

        if (string.IsNullOrWhiteSpace(config.Email))
        {
            throw new InvalidOperationException("DevSeeding:SalesAgent:Email is required.");
        }

        if (string.IsNullOrWhiteSpace(config.Password))
        {
            throw new InvalidOperationException("DevSeeding:SalesAgent:Password is required.");
        }

        if (string.IsNullOrWhiteSpace(config.ManagerEmail))
        {
            throw new InvalidOperationException("DevSeeding:SalesAgent:ManagerEmail is required.");
        }
    }
}
