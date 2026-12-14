using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SalesCRM.Application.DTOs.Dashboard;
using SalesCRM.Application.Interfaces;
using SalesCRM.Application.Services;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Infrastructure.Identity;
using SalesCRM.Infrastructure.Identity.Options;

namespace SalesCRM.UnitTests;

public class AuthSecurityUnitTests
{
    private static JwtOptions CreateValidJwtOptions(int expiryMinutes = 15) => new()
    {
        Issuer = "SalesCRM.API.Test",
        Audience = "SalesCRM.Client.Test",
        SigningKey = "UnitTest_Secret_Signing_Key_At_Least_32_Bytes_Long_2026!",
        AccessTokenExpirationMinutes = expiryMinutes,
        RefreshTokenExpirationDays = 7
    };

    [Fact]
    public void JwtTokenService_GeneratesValidTokenWithExpectedClaimsAndExpiration()
    {
        var jwtOptions = CreateValidJwtOptions(expiryMinutes: 20);
        var service = new JwtTokenService(Options.Create(jwtOptions));

        var user = new ApplicationUser
        {
            FullName = "Unit Test Manager",
            Email = "manager@unit.test",
            UserName = "manager@unit.test"
        };

        var beforeUtc = DateTime.UtcNow;
        var result = service.GenerateAccessToken(user, [RoleNames.Manager]);
        var afterUtc = DateTime.UtcNow;

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.InRange(result.ExpiresAtUtc, beforeUtc.AddMinutes(19), afterUtc.AddMinutes(21));

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(
            result.AccessToken,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                NameClaimType = JwtRegisteredClaimNames.Sub,
                RoleClaimType = "role"
            },
            out var validatedToken);

        var jwt = Assert.IsType<JwtSecurityToken>(validatedToken);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal(user.Id.ToString(), principal.FindFirstValue(JwtRegisteredClaimNames.Sub));
        Assert.Equal(user.Email, principal.FindFirstValue(JwtRegisteredClaimNames.Email));
        Assert.True(principal.IsInRole(RoleNames.Manager));
        Assert.False(principal.IsInRole(RoleNames.SuperAdmin));
        Assert.Null(principal.FindFirst("passwordHash"));
    }

    [Fact]
    public void JwtOptionsValidator_RejectsWeakSigningKey()
    {
        var validator = new JwtOptionsValidator();
        var options = CreateValidJwtOptions();
        options.SigningKey = "too-short";

        var result = validator.Validate(null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public async Task IdentityPasswordHasherAndValidator_EnforceComplexityAndSecureHashing()
    {
        var user = new ApplicationUser { FullName = "Password Tester", Email = "pwd@unit.test" };
        var hasher = new PasswordHasher<ApplicationUser>();

        const string strongPassword = "Strong!Password2026";
        var hash = hasher.HashPassword(user, strongPassword);

        Assert.NotEqual(strongPassword, hash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, strongPassword));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, "Wrong!Password2026"));

        var identityOptions = Options.Create(new IdentityOptions
        {
            Password = new PasswordOptions
            {
                RequiredLength = 10,
                RequireDigit = true,
                RequireLowercase = true,
                RequireUppercase = true,
                RequireNonAlphanumeric = true,
                RequiredUniqueChars = 4
            }
        });

        var validator = new PasswordValidator<ApplicationUser>();
        var manager = new UserManager<ApplicationUser>(
            new FakeUserStore(),
            identityOptions,
            hasher,
            [],
            [validator],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);

        var weakResult = await validator.ValidateAsync(manager, user, "weak");
        var strongResult = await validator.ValidateAsync(manager, user, strongPassword);

        Assert.False(weakResult.Succeeded);
        Assert.True(strongResult.Succeeded);
    }

    [Fact]
    public void RefreshToken_HashAndLifecycleState_BehaveSecurely()
    {
        var service = new RefreshTokenService(
            null!,
            Options.Create(CreateValidJwtOptions()),
            null!);

        var raw1 = service.GenerateRawToken();
        var raw2 = service.GenerateRawToken();
        var hash1a = service.HashToken(raw1);
        var hash1b = service.HashToken(raw1);

        Assert.NotEqual(raw1, raw2);
        Assert.NotEqual(raw1, hash1a);
        Assert.Equal(64, hash1a.Length);
        Assert.Equal(hash1a, hash1b);

        var now = DateTime.UtcNow;
        var activeToken = new RefreshToken
        {
            UserId = Guid.NewGuid(),
            TokenFamilyId = Guid.NewGuid(),
            TokenHash = hash1a,
            CreatedAt = now,
            ExpiresAt = now.AddDays(7)
        };

        Assert.True(activeToken.IsActive(now));
        Assert.False(activeToken.IsRevoked);
        Assert.False(activeToken.IsExpired(now));

        activeToken.RevokedAt = now;
        Assert.True(activeToken.IsRevoked);
        Assert.False(activeToken.IsActive(now));

        var expiredToken = new RefreshToken
        {
            UserId = Guid.NewGuid(),
            TokenFamilyId = Guid.NewGuid(),
            TokenHash = hash1a,
            CreatedAt = now.AddDays(-8),
            ExpiresAt = now.AddMinutes(-1)
        };

        Assert.True(expiredToken.IsExpired(now));
        Assert.False(expiredToken.IsActive(now));
    }

    [Fact]
    public void ResourceAuthorizationService_EnforcesAgentAndManagerTeamIsolation()
    {
        var managerId = Guid.NewGuid();
        var otherManagerId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        var otherAgentId = Guid.NewGuid();
        var hierarchyStub = new StubUserHierarchyReader();

        var agentService = new ResourceAuthorizationService(
            new StubCurrentUserService(agentId, RoleNames.SalesAgent, true),
            hierarchyStub);
        Assert.True(agentService.CanAccessAssignedResource(agentId, managerId));
        Assert.False(agentService.CanAccessAssignedResource(otherAgentId, managerId));
        Assert.False(agentService.CanAccessAssignedResource(null, null));

        var managerService = new ResourceAuthorizationService(
            new StubCurrentUserService(managerId, RoleNames.Manager, true),
            hierarchyStub);
        Assert.True(managerService.CanAccessAssignedResource(agentId, managerId));
        Assert.False(managerService.CanAccessAssignedResource(agentId, otherManagerId));
        Assert.False(managerService.CanAccessAssignedResource(agentId, null));
        Assert.False(managerService.CanAccessAssignedResource(null, managerId));

        var superAdminService = new ResourceAuthorizationService(
            new StubCurrentUserService(Guid.NewGuid(), RoleNames.SuperAdmin, true),
            hierarchyStub);
        Assert.True(superAdminService.CanAccessAssignedResource(otherAgentId, otherManagerId));
        Assert.True(superAdminService.CanAccessAssignedResource(null, null));

        var unauthService = new ResourceAuthorizationService(
            new StubCurrentUserService(null, null, false),
            hierarchyStub);
        Assert.False(unauthService.CanAccessAssignedResource(agentId, managerId));
    }

    [Fact]
    public void ResourceAuthorizationService_EnforcesManagerPrivilegeRestrictions()
    {
        var managerId = Guid.NewGuid();
        var otherManagerId = Guid.NewGuid();
        var hierarchyStub = new StubUserHierarchyReader();

        var superAdminService = new ResourceAuthorizationService(
            new StubCurrentUserService(Guid.NewGuid(), RoleNames.SuperAdmin, true),
            hierarchyStub);
        Assert.True(superAdminService.CanAssignRole(RoleNames.SuperAdmin));
        Assert.True(superAdminService.CanAssignRole(RoleNames.Manager));
        Assert.True(superAdminService.CanAssignRole(RoleNames.SalesAgent));
        Assert.False(superAdminService.CanAssignRole("UnknownRole"));
        Assert.True(superAdminService.CanAssignAgentToManager(otherManagerId));

        var managerService = new ResourceAuthorizationService(
            new StubCurrentUserService(managerId, RoleNames.Manager, true),
            hierarchyStub);
        Assert.False(managerService.CanAssignRole(RoleNames.SuperAdmin));
        Assert.False(managerService.CanAssignRole(RoleNames.Manager));
        Assert.True(managerService.CanAssignRole(RoleNames.SalesAgent));
        Assert.True(managerService.CanAssignAgentToManager(managerId));
        Assert.False(managerService.CanAssignAgentToManager(otherManagerId));
        Assert.False(managerService.CanAssignAgentToManager(null));

        var agentService = new ResourceAuthorizationService(
            new StubCurrentUserService(Guid.NewGuid(), RoleNames.SalesAgent, true),
            hierarchyStub);
        Assert.False(agentService.CanAssignRole(RoleNames.SalesAgent));
        Assert.False(agentService.CanAssignRole(RoleNames.Manager));
        Assert.False(agentService.CanAssignRole(RoleNames.SuperAdmin));
        Assert.False(agentService.CanAssignAgentToManager(managerId));
    }

    [Fact]
    public void DashboardDateRangeHelper_ParsesValidRangesAndResolvesUtcWindows()
    {
        Assert.True(DashboardDateRangeHelper.TryParse(null, out var defaultRange));
        Assert.Equal(DashboardDateRange.Last30Days, defaultRange);

        Assert.True(DashboardDateRangeHelper.TryParse("last7Days", out var r7));
        Assert.Equal(DashboardDateRange.Last7Days, r7);

        Assert.True(DashboardDateRangeHelper.TryParse("last90Days", out var r90));
        Assert.Equal(DashboardDateRange.Last90Days, r90);

        Assert.True(DashboardDateRangeHelper.TryParse("currentYear", out var rYtd));
        Assert.Equal(DashboardDateRange.CurrentYear, rYtd);

        Assert.False(DashboardDateRangeHelper.TryParse("allTime", out _));
        Assert.False(DashboardDateRangeHelper.TryParse("invalid", out _));

        var now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        var w7 = DashboardDateRangeHelper.ResolveWindow(DashboardDateRange.Last7Days, now);
        Assert.Equal(now.AddDays(-7), w7.FromUtc);
        Assert.Equal(now, w7.ToUtc);

        var wYear = DashboardDateRangeHelper.ResolveWindow(DashboardDateRange.CurrentYear, now);
        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), wYear.FromUtc);
        Assert.Equal(now, wYear.ToUtc);
    }

    [Fact]
    public void JwtOptionsValidator_RejectsExcessiveAccessTokenLifetime()
    {
        var validator = new JwtOptionsValidator();
        var options = CreateValidJwtOptions(expiryMinutes: 61);

        var result = validator.Validate(null, options);

        Assert.True(result.Failed);
    }

    private sealed class StubCurrentUserService(Guid? userId, string? role, bool isAuthenticated) : ICurrentUserService
    {
        public Guid? UserId => userId;
        public string? Email => null;
        public string? Role => role;
        public bool IsAuthenticated => isAuthenticated;
        public bool IsInRole(string roleName) => isAuthenticated && string.Equals(role, roleName, StringComparison.Ordinal);
    }

    private sealed class StubUserHierarchyReader : IUserHierarchyReader
    {
        public Task<Guid?> GetAssignedAgentManagerIdAsync(Guid agentUserId, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);

        public Task<bool> IsValidActiveManagerAsync(Guid managerUserId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> IsSalesAgentAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class FakeUserStore : IUserStore<ApplicationUser>
    {
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotImplementedException();
        public void Dispose() { }
        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(user.NormalizedUserName);
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(user.Id.ToString());
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(user.UserName);
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
