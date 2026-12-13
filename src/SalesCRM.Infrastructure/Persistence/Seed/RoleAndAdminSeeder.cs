using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Infrastructure.Identity.Options;

namespace SalesCRM.Infrastructure.Persistence.Seed;

/// <summary>
/// Idempotently seeds required roles and configured initial SuperAdmin and Manager accounts.
/// </summary>
public sealed class RoleAndAdminSeeder(
    RoleManager<Role> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<AdminSeedingOptions> seedingOptions,
    IAuditLogService auditLogService,
    ILogger<RoleAndAdminSeeder> logger) : IRoleAndAdminSeeder
{
    private static readonly (string Name, string Description)[] RequiredRoles =
    [
        (RoleNames.SuperAdmin, "Full administrative governance and audit oversight."),
        (RoleNames.Manager, "Operational management of agents, leads, and team reports."),
        (RoleNames.SalesAgent, "Sales executive with access restricted to assigned records.")
    ];

    public async Task SeedAsync(
        bool requireAdminsWhenMissing = false,
        CancellationToken cancellationToken = default)
    {
        await EnsureRolesExistAsync();

        var options = seedingOptions.Value;
        var hasSuperAdminConfig = HasAnyField(options.SuperAdmin);
        var hasManagerConfig = HasAnyField(options.Manager);

        if (!options.Enabled && !hasSuperAdminConfig && !hasManagerConfig)
        {
            if (requireAdminsWhenMissing)
            {
                var existingSuperAdmins = await userManager.GetUsersInRoleAsync(RoleNames.SuperAdmin);
                var existingManagers = await userManager.GetUsersInRoleAsync(RoleNames.Manager);

                if (existingSuperAdmins.Count == 0 || existingManagers.Count == 0)
                {
                    throw new InvalidOperationException(
                        "Initial SuperAdmin and Manager accounts are missing and AdminSeeding configuration is not provided.");
                }
            }

            logger.LogInformation("Initial admin seeding is not configured; skipped admin user creation.");
            return;
        }

        if (options.Enabled)
        {
            ValidateAccountConfig(options.SuperAdmin, $"{AdminSeedingOptions.SectionName}:SuperAdmin");
            ValidateAccountConfig(options.Manager, $"{AdminSeedingOptions.SectionName}:Manager");

            if (string.Equals(
                    options.SuperAdmin!.Email!.Trim(),
                    options.Manager!.Email!.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "AdminSeeding:SuperAdmin:Email and AdminSeeding:Manager:Email must be distinct.");
            }
        }
        else
        {
            if (hasSuperAdminConfig)
            {
                ValidateAccountConfig(options.SuperAdmin, $"{AdminSeedingOptions.SectionName}:SuperAdmin");
            }

            if (hasManagerConfig)
            {
                ValidateAccountConfig(options.Manager, $"{AdminSeedingOptions.SectionName}:Manager");
            }
        }

        if (options.SuperAdmin is not null && hasSuperAdminConfig)
        {
            await EnsureAdminUserAsync(options.SuperAdmin, RoleNames.SuperAdmin, cancellationToken);
        }

        if (options.Manager is not null && hasManagerConfig)
        {
            await EnsureAdminUserAsync(options.Manager, RoleNames.Manager, cancellationToken);
        }
    }

    private async Task EnsureRolesExistAsync()
    {
        foreach (var (roleName, description) in RequiredRoles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var role = new Role(roleName)
            {
                Description = description,
                CreatedAt = DateTime.UtcNow
            };

            var result = await roleManager.CreateAsync(role);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create role '{roleName}': {errors}");
            }
        }
    }

    private async Task EnsureAdminUserAsync(
        AdminSeedAccountOptions config,
        string roleName,
        CancellationToken cancellationToken)
    {
        var existingRoleUsers = await userManager.GetUsersInRoleAsync(roleName);
        if (existingRoleUsers.Count > 0)
        {
            // Never overwrite or reset passwords for an existing admin account.
            return;
        }

        var email = config.Email!.Trim();
        var existingByEmail = await userManager.FindByEmailAsync(email);
        if (existingByEmail is not null)
        {
            if (!await userManager.IsInRoleAsync(existingByEmail, roleName))
            {
                var roleResult = await userManager.AddToRoleAsync(existingByEmail, roleName);
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to assign role '{roleName}' to existing user: {errors}");
                }
            }

            return;
        }

        var user = new ApplicationUser
        {
            FullName = config.FullName!.Trim(),
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await userManager.CreateAsync(user, config.Password!);
        if (!createResult.Succeeded)
        {
            var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed initial '{roleName}' user: {errors}");
        }

        var addRoleResult = await userManager.AddToRoleAsync(user, roleName);
        if (!addRoleResult.Succeeded)
        {
            var errors = string.Join("; ", addRoleResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign role '{roleName}' to seeded user: {errors}");
        }

        await auditLogService.LogAsync(
            user.Id,
            "AdminAccountSeeded",
            nameof(ApplicationUser),
            user.Id.ToString(),
            null,
            $"{{\"role\":\"{roleName}\"}}",
            null,
            cancellationToken);

        logger.LogInformation("Seeded initial {RoleName} account.", roleName);
    }

    private static bool HasAnyField(AdminSeedAccountOptions? account) =>
        account is not null &&
        (!string.IsNullOrWhiteSpace(account.Email) ||
         !string.IsNullOrWhiteSpace(account.FullName) ||
         !string.IsNullOrWhiteSpace(account.Password));

    private static void ValidateAccountConfig(AdminSeedAccountOptions? account, string sectionPath)
    {
        if (account is null)
        {
            throw new InvalidOperationException($"{sectionPath} configuration section is required.");
        }

        if (string.IsNullOrWhiteSpace(account.FullName))
        {
            throw new InvalidOperationException($"{sectionPath}:FullName is required.");
        }

        if (string.IsNullOrWhiteSpace(account.Email))
        {
            throw new InvalidOperationException($"{sectionPath}:Email is required.");
        }

        if (string.IsNullOrWhiteSpace(account.Password))
        {
            throw new InvalidOperationException($"{sectionPath}:Password is required.");
        }
    }
}
