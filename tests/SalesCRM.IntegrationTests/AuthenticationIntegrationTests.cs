using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SalesCRM.Application.DTOs.Auth;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Infrastructure.Persistence;
using SalesCRM.IntegrationTests.TestHelpers;

namespace SalesCRM.IntegrationTests;

public sealed class AuthenticationIntegrationTests : IAsyncLifetime
{
    private const string RefreshCookieName = "salescrm_refresh_token";

    private readonly string _testDbName = $"SalesCRMDb_AuthTest_{Guid.NewGuid():N}";
    private readonly string _jwtSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private readonly string _superAdminEmail = $"superadmin_{Guid.NewGuid():N}@test.local";
    private readonly string _superAdminPassword = $"Sa!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#9";
    private readonly string _managerEmail = $"manager_{Guid.NewGuid():N}@test.local";
    private readonly string _managerPassword = $"Mg!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}@7";

    private WebApplicationFactory<Program> _factory = null!;

    public async Task InitializeAsync()
    {
        var testConnectionString =
            $"Server=Piyush-PC\\SQLEXPRESS;Database={_testDbName};Trusted_Connection=True;TrustServerCertificate=True";

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("IntegrationTesting");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = testConnectionString,
                    ["SkipStartupSeed"] = "true",
                    ["Jwt:Issuer"] = "SalesCRM.API",
                    ["Jwt:Audience"] = "SalesCRM.Client",
                    ["Jwt:SigningKey"] = _jwtSigningKey,
                    ["Jwt:AccessTokenExpirationMinutes"] = "15",
                    ["Jwt:RefreshTokenExpirationDays"] = "7",
                    ["RateLimiting:LoginPermitLimit"] = "100",
                    ["RateLimiting:RefreshPermitLimit"] = "100",
                    ["AdminSeeding:Enabled"] = "true",
                    ["AdminSeeding:SuperAdmin:FullName"] = "Test SuperAdmin",
                    ["AdminSeeding:SuperAdmin:Email"] = _superAdminEmail,
                    ["AdminSeeding:SuperAdmin:Password"] = _superAdminPassword,
                    ["AdminSeeding:Manager:FullName"] = "Test Manager",
                    ["AdminSeeding:Manager:Email"] = _managerEmail,
                    ["AdminSeeding:Manager:Password"] = _managerPassword
                });
            });

            builder.ConfigureServices(services =>
            {
                var dbOptionDescriptors = services
                    .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                                d.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration", StringComparison.Ordinal) == true)
                    .ToList();
                foreach (var descriptor in dbOptionDescriptors)
                {
                    services.Remove(descriptor);
                }

                services.AddDbContext<AppDbContext>(options =>
                    options.UseSqlServer(testConnectionString, sqlOptions =>
                        sqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

                services.AddControllers()
                    .AddApplicationPart(typeof(PolicyProbeController).Assembly);
            });
        });

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        EnsureIsolatedTestDatabase(dbContext);
        await dbContext.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
        await seeder.SeedAsync();
    }

    public async Task DisposeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        EnsureIsolatedTestDatabase(dbContext);
        await dbContext.Database.EnsureDeletedAsync();
        await _factory.DisposeAsync();
    }

    private void EnsureIsolatedTestDatabase(AppDbContext dbContext)
    {
        var databaseName = dbContext.Database.GetDbConnection().Database;
        if (!string.Equals(databaseName, _testDbName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Safety guard aborted operation: expected test database '{_testDbName}', but context targeted '{databaseName}'.");
        }
    }

    [Fact]
    public async Task AdminSeeding_IsIdempotentAndDoesNotResetExistingPasswords()
    {
        using var scope = _factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<Role>>();

        var superAdminBefore = await userManager.FindByEmailAsync(_superAdminEmail);
        var managerBefore = await userManager.FindByEmailAsync(_managerEmail);
        Assert.NotNull(superAdminBefore);
        Assert.NotNull(managerBefore);

        var superAdminHashBefore = superAdminBefore.PasswordHash;
        var managerHashBefore = managerBefore.PasswordHash;

        // Run seeder a second time to verify idempotency.
        await seeder.SeedAsync();

        var rolesCount = await roleManager.Roles.CountAsync();
        Assert.Equal(3, rolesCount);

        var superAdminAfter = await userManager.FindByEmailAsync(_superAdminEmail);
        var managerAfter = await userManager.FindByEmailAsync(_managerEmail);

        Assert.Equal(superAdminHashBefore, superAdminAfter!.PasswordHash);
        Assert.Equal(managerHashBefore, managerAfter!.PasswordHash);
        Assert.True(await userManager.IsInRoleAsync(superAdminAfter, RoleNames.SuperAdmin));
        Assert.True(await userManager.IsInRoleAsync(managerAfter, RoleNames.Manager));
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsAccessTokenAndSetsHttpOnlyCookie()
    {
        using var client = CreateNoCookieClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = _superAdminEmail,
            Password = _superAdminPassword
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);

        var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.AccessToken));
        Assert.Equal(_superAdminEmail, payload.Email);
        Assert.Equal(RoleNames.SuperAdmin, payload.Role);

        var refreshCookie = ExtractRefreshCookie(response);
        Assert.False(string.IsNullOrWhiteSpace(refreshCookie.Value));
        Assert.Contains("httponly", refreshCookie.SetCookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", refreshCookie.SetCookieHeader, StringComparison.OrdinalIgnoreCase);

        // Ensure raw refresh token is NOT stored in SQL Server; only its SHA-256 hash is persisted.
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var refreshService = scope.ServiceProvider.GetRequiredService<IRefreshTokenService>();
        var expectedHash = refreshService.HashToken(refreshCookie.Value);

        var storedToken = await dbContext.RefreshTokens
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.TokenHash == expectedHash);
        Assert.NotNull(storedToken);
        Assert.Null(await dbContext.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == refreshCookie.Value));
    }

    [Fact]
    public async Task Login_WithInvalidPassword_Returns401WithGenericMessage()
    {
        using var client = CreateNoCookieClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = _managerEmail,
            Password = "WrongPassword!2026"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Invalid email or password.", body);
    }

    [Fact]
    public async Task Login_WithUnknownEmail_Returns401WithGenericMessage()
    {
        using var client = CreateNoCookieClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = $"unknown_{Guid.NewGuid():N}@test.local",
            Password = "SomePassword!2026"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Invalid email or password.", body);
    }

    [Fact]
    public async Task Login_WithInactiveAccount_Returns401AndRejectsLogin()
    {
        var (email, password) = await CreateUserAsync(RoleNames.SalesAgent, isActive: false);
        using var client = CreateNoCookieClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_AfterRepeatedFailures_LocksOutAccountAndRejectsValidPassword()
    {
        var (email, password) = await CreateUserAsync(RoleNames.SalesAgent, isActive: true);
        using var client = CreateNoCookieClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failedResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
            {
                Email = email,
                Password = "Wrong!Password2026"
            });

            Assert.Equal(HttpStatusCode.Unauthorized, failedResponse.StatusCode);
        }

        // Now even the valid password must be rejected while locked out.
        var lockedResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.Unauthorized, lockedResponse.StatusCode);
        var body = await lockedResponse.Content.ReadAsStringAsync();
        Assert.Contains("locked", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Me_WhenAuthenticated_ReturnsSafeProfileAndRoles()
    {
        using var client = CreateNoCookieClient();
        var (auth, _) = await LoginAsync(client, _managerEmail, _managerPassword);

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var response = await client.SendAsync(meRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.NotNull(profile);
        Assert.Equal(_managerEmail, profile.Email);
        Assert.True(profile.IsActive);
        Assert.Contains(RoleNames.Manager, profile.Roles);

        var rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", rawBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProtectedEndpoints_WhenUnauthenticated_Return401()
    {
        using var client = CreateNoCookieClient();

        var meResponse = await client.GetAsync("/api/v1/auth/me");
        var logoutResponse = await client.PostAsync("/api/v1/auth/logout", null);
        var policyResponse = await client.GetAsync("/api/v1/test-policies/super-admin");

        Assert.Equal(HttpStatusCode.Unauthorized, meResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, logoutResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, policyResponse.StatusCode);
    }

    [Fact]
    public async Task RoleBasedAuthorization_EnforcesAllFivePoliciesAcrossThreeRoles()
    {
        var (agentEmail, agentPassword) = await CreateUserAsync(RoleNames.SalesAgent, isActive: true);
        using var client = CreateNoCookieClient();

        var (superAuth, _) = await LoginAsync(client, _superAdminEmail, _superAdminPassword);
        var (managerAuth, _) = await LoginAsync(client, _managerEmail, _managerPassword);
        var (agentAuth, _) = await LoginAsync(client, agentEmail, agentPassword);

        // SuperAdminOnly
        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, "/api/v1/test-policies/super-admin", superAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/super-admin", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/super-admin", agentAuth.AccessToken));

        // AdminAccess & ManagerOrSuperAdmin
        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, "/api/v1/test-policies/admin-access", superAuth.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, "/api/v1/test-policies/admin-access", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/admin-access", agentAuth.AccessToken));

        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, "/api/v1/test-policies/manager-or-super-admin", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/manager-or-super-admin", agentAuth.AccessToken));

        // SalesAgentAccess
        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, "/api/v1/test-policies/sales-agent", agentAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/sales-agent", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/sales-agent", superAuth.AccessToken));
    }

    [Fact]
    public async Task Refresh_RotatesTokenAndRevokesPreviousAndDetectsReuse()
    {
        using var client = CreateNoCookieClient();
        var (_, initialCookie) = await LoginAsync(client, _superAdminEmail, _superAdminPassword);

        // 1. Valid refresh rotates token and issues a new cookie.
        using var refreshRequest1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshRequest1.Headers.Add("Cookie", $"{RefreshCookieName}={initialCookie}");
        var refreshResponse1 = await client.SendAsync(refreshRequest1);

        Assert.Equal(HttpStatusCode.OK, refreshResponse1.StatusCode);
        var rotatedPayload = await refreshResponse1.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(rotatedPayload);
        Assert.False(string.IsNullOrWhiteSpace(rotatedPayload.AccessToken));

        var rotatedCookie = ExtractRefreshCookie(refreshResponse1).Value;
        Assert.NotEqual(initialCookie, rotatedCookie);

        // 2. Replaying the already-rotated initial cookie triggers reuse detection and revokes the entire token family.
        using var reuseRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        reuseRequest.Headers.Add("Cookie", $"{RefreshCookieName}={initialCookie}");
        var reuseResponse = await client.SendAsync(reuseRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);

        // 3. Consequently, even the latest rotated token in that compromised family must now be rejected.
        using var postReuseRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        postReuseRequest.Headers.Add("Cookie", $"{RefreshCookieName}={rotatedCookie}");
        var postReuseResponse = await client.SendAsync(postReuseRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, postReuseResponse.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reuseAuditLogged = await dbContext.AuditLogs
            .AsNoTracking()
            .AnyAsync(a => a.Action == "RefreshTokenReuseDetected");
        Assert.True(reuseAuditLogged);
    }

    [Fact]
    public async Task Logout_RevokesRefreshTokenClearsCookieAndRejectsSubsequentRefresh()
    {
        using var client = CreateNoCookieClient();
        var (auth, refreshCookie) = await LoginAsync(client, _managerEmail, _managerPassword);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        logoutRequest.Headers.Add("Cookie", $"{RefreshCookieName}={refreshCookie}");

        var logoutResponse = await client.SendAsync(logoutRequest);

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        var clearedCookieHeader = logoutResponse.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith($"{RefreshCookieName}="));
        Assert.Contains("expires=Thu, 01 Jan 1970", clearedCookieHeader, StringComparison.OrdinalIgnoreCase);

        // Reusing the revoked refresh token must fail.
        using var refreshAfterLogout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshAfterLogout.Headers.Add("Cookie", $"{RefreshCookieName}={refreshCookie}");
        var refreshResponse = await client.SendAsync(refreshAfterLogout);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task Refresh_ConcurrentRequestsWithSameToken_AllowsAtMostOneAndRevokesFamily()
    {
        using var client1 = CreateNoCookieClient();
        using var client2 = CreateNoCookieClient();
        var (_, initialCookie) = await LoginAsync(client1, _superAdminEmail, _superAdminPassword);

        using var barrier = new SemaphoreSlim(0, 2);

        async Task<(HttpStatusCode StatusCode, string? RotatedCookie)> SendRefreshAsync(HttpClient client)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
            req.Headers.Add("Cookie", $"{RefreshCookieName}={initialCookie}");
            await barrier.WaitAsync();
            var resp = await client.SendAsync(req);
            if (resp.StatusCode == HttpStatusCode.OK)
            {
                return (resp.StatusCode, ExtractRefreshCookie(resp).Value);
            }
            return (resp.StatusCode, null);
        }

        var task1 = Task.Run(() => SendRefreshAsync(client1));
        var task2 = Task.Run(() => SendRefreshAsync(client2));
        await Task.Delay(100);
        barrier.Release(2);

        var results = await Task.WhenAll(task1, task2);
        var successCount = results.Count(r => r.StatusCode == HttpStatusCode.OK);
        var unauthorizedCount = results.Count(r => r.StatusCode == HttpStatusCode.Unauthorized);

        Assert.Equal(1, successCount);
        Assert.Equal(1, unauthorizedCount);

        // Because the concurrent duplicate attempt replayed a newly-revoked token, the entire family is revoked.
        var rotatedCookie = results.Single(r => r.StatusCode == HttpStatusCode.OK).RotatedCookie!;
        using var followUp = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        followUp.Headers.Add("Cookie", $"{RefreshCookieName}={rotatedCookie}");
        var followUpResponse = await client1.SendAsync(followUp);
        Assert.Equal(HttpStatusCode.Unauthorized, followUpResponse.StatusCode);
    }

    [Fact]
    public async Task ResourceAndPrivilegeAuthorization_EnforceAgentOwnershipAndManagerRestrictions()
    {
        var (agent1Email, agent1Password) = await CreateUserAsync(RoleNames.SalesAgent, isActive: true);
        var (agent2Email, agent2Password) = await CreateUserAsync(RoleNames.SalesAgent, isActive: true);
        using var client = CreateNoCookieClient();

        var (superAuth, _) = await LoginAsync(client, _superAdminEmail, _superAdminPassword);
        var (managerAuth, _) = await LoginAsync(client, _managerEmail, _managerPassword);
        var (agent1Auth, _) = await LoginAsync(client, agent1Email, agent1Password);
        var (agent2Auth, _) = await LoginAsync(client, agent2Email, agent2Password);

        // Assign agent1 to manager; keep agent2 unassigned.
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var agent1 = await userManager.FindByIdAsync(agent1Auth.UserId.ToString());
            agent1!.ManagerId = managerAuth.UserId;
            await userManager.UpdateAsync(agent1);
        }

        // SalesAgent can access only resources with their own authenticated UserId, never another agent's or missing ownership.
        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, $"/api/v1/test-policies/agent-resource?assignedAgentId={agent1Auth.UserId}", agent1Auth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, $"/api/v1/test-policies/agent-resource?assignedAgentId={agent2Auth.UserId}", agent1Auth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/agent-resource", agent1Auth.AccessToken));

        // Manager can access only resources belonging to their currently assigned SalesAgents (agent1), not unassigned agent2.
        Assert.Equal(HttpStatusCode.OK, await GetWithTokenAsync(client, $"/api/v1/test-policies/agent-resource?assignedAgentId={agent1Auth.UserId}", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, $"/api/v1/test-policies/agent-resource?assignedAgentId={agent2Auth.UserId}", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await GetWithTokenAsync(client, "/api/v1/test-policies/agent-resource", managerAuth.AccessToken));

        // Manager cannot assign SuperAdmin or Manager roles, and cannot assign agents to another Manager.
        Assert.Equal(HttpStatusCode.Forbidden, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-role?targetRole={RoleNames.SuperAdmin}", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-role?targetRole={RoleNames.Manager}", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-role?targetRole={RoleNames.SalesAgent}", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-agent-manager?targetManagerId={managerAuth.UserId}", managerAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-agent-manager?targetManagerId={Guid.NewGuid()}", managerAuth.AccessToken));

        // SuperAdmin can assign Manager/SalesAgent; SalesAgent cannot call assign-role or assign-agent-manager.
        Assert.Equal(HttpStatusCode.OK, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-role?targetRole={RoleNames.Manager}", superAuth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-role?targetRole={RoleNames.SalesAgent}", agent1Auth.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, await PostWithTokenAsync(client, $"/api/v1/test-policies/assign-agent-manager?targetManagerId={managerAuth.UserId}", agent1Auth.AccessToken));
    }

    private static async Task<HttpStatusCode> PostWithTokenAsync(HttpClient client, string path, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private HttpClient CreateNoCookieClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        HandleCookies = false
    });

    private async Task<(AuthResponse Auth, string RefreshCookie)> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        var cookie = ExtractRefreshCookie(response).Value;
        return (auth, cookie);
    }

    private static async Task<HttpStatusCode> GetWithTokenAsync(HttpClient client, string path, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<(string Email, string Password)> CreateUserAsync(string roleName, bool isActive)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"user_{Guid.NewGuid():N}@test.local";
        var password = $"Usr!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#4";

        var user = new ApplicationUser
        {
            FullName = "Test User",
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            IsActive = isActive
        };

        var createResult = await userManager.CreateAsync(user, password);
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(e => e.Description)));

        var roleResult = await userManager.AddToRoleAsync(user, roleName);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(e => e.Description)));

        return (email, password);
    }

    private static (string Value, string SetCookieHeader) ExtractRefreshCookie(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var header = setCookies.Single(h => h.StartsWith($"{RefreshCookieName}=", StringComparison.Ordinal));
        var firstSegment = header.Split(';', 2)[0];
        var value = firstSegment[(RefreshCookieName.Length + 1)..];
        return (value, header);
    }
}
