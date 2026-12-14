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
using SalesCRM.Application.DTOs.Dashboard;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Domain.Enums;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.IntegrationTests;

public sealed class DashboardIntegrationTests : IAsyncLifetime
{
    private readonly string _testDbName = $"SalesCRMDb_DashTest_{Guid.NewGuid():N}";
    private readonly string _jwtSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private readonly string _superAdminEmail = $"dash_sa_{Guid.NewGuid():N}@test.local";
    private readonly string _superAdminPassword = $"Sa!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#9";
    private readonly string _manager1Email = $"dash_mgr1_{Guid.NewGuid():N}@test.local";
    private readonly string _manager1Password = $"Mg!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}@7";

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
                    ["RateLimiting:DashboardPermitLimit"] = "200",
                    ["AdminSeeding:Enabled"] = "true",
                    ["AdminSeeding:SuperAdmin:FullName"] = "Dashboard SuperAdmin",
                    ["AdminSeeding:SuperAdmin:Email"] = _superAdminEmail,
                    ["AdminSeeding:SuperAdmin:Password"] = _superAdminPassword,
                    ["AdminSeeding:Manager:FullName"] = "Manager One",
                    ["AdminSeeding:Manager:Email"] = _manager1Email,
                    ["AdminSeeding:Manager:Password"] = _manager1Password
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
        if (_factory is not null)
        {
            using var scope = _factory.Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            EnsureIsolatedTestDatabase(dbContext);
            await dbContext.Database.EnsureDeletedAsync();
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task DashboardEndpoints_WhenUnauthenticated_Return401()
    {
        using var client = CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/dashboard/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/dashboard/superadmin")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/dashboard/manager")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/dashboard/sales-agent")).StatusCode);
    }

    [Fact]
    public async Task Overview_WhenCrmTablesEmpty_ReturnsZeroCountsAndAllSevenStatusBuckets()
    {
        using var client = CreateClient();
        var superAuth = await LoginAsync(client, _superAdminEmail, _superAdminPassword);
        var managerAuth = await LoginAsync(client, _manager1Email, _manager1Password);

        var superResp = await GetOverviewAsync(client, superAuth.AccessToken, "/api/v1/dashboard/overview?range=last30Days");
        Assert.NotNull(superResp.SuperAdmin);
        Assert.Equal(RoleNames.SuperAdmin, superResp.Role);
        Assert.Equal(2, superResp.SuperAdmin.TotalUsers);
        Assert.Equal(0, superResp.SuperAdmin.TotalLeads);
        Assert.Equal(0, superResp.SuperAdmin.TotalCustomers);
        Assert.Equal(0, superResp.SuperAdmin.PendingFollowUps);
        Assert.Equal(0, superResp.SuperAdmin.OverdueFollowUps);
        Assert.Equal(0m, superResp.SuperAdmin.SalesPerformance.ConversionRatePercent);
        Assert.Equal(7, superResp.SuperAdmin.LeadStatusDistribution.Count);
        Assert.All(superResp.SuperAdmin.LeadStatusDistribution, item => Assert.Equal(0, item.Count));

        var managerResp = await GetOverviewAsync(client, managerAuth.AccessToken, "/api/v1/dashboard/overview?range=last30Days");
        Assert.NotNull(managerResp.Manager);
        Assert.Equal(0, managerResp.Manager.TeamSize);
        Assert.Equal(0, managerResp.Manager.TotalTeamLeads);
        Assert.Empty(managerResp.Manager.AgentLeaderboard);
        Assert.Equal(7, managerResp.Manager.LeadStatusDistribution.Count);
    }

    [Fact]
    public async Task DashboardData_EnforcesStrictRoleIsolationAccuracyAndDateFiltering()
    {
        using var client = CreateClient();
        var (_, manager2Email, manager2Password) = await CreateUserAsync("Manager Two", RoleNames.Manager, managerId: null);

        var superAuth = await LoginAsync(client, _superAdminEmail, _superAdminPassword);
        var manager1Auth = await LoginAsync(client, _manager1Email, _manager1Password);
        var manager2Auth = await LoginAsync(client, manager2Email, manager2Password);

        var (_, agent1Email, agent1Password) = await CreateUserAsync("Agent One", RoleNames.SalesAgent, manager1Auth.UserId);
        var (agent2UserId, _, _) = await CreateUserAsync("Agent Two", RoleNames.SalesAgent, manager1Auth.UserId, isActive: false);
        var (_, agent3Email, agent3Password) = await CreateUserAsync("Agent Three", RoleNames.SalesAgent, manager2Auth.UserId);
        var (unassignedUserId, _, _) = await CreateUserAsync("Agent Unassigned", RoleNames.SalesAgent, managerId: null);

        var agent1Auth = await LoginAsync(client, agent1Email, agent1Password);
        var agent3Auth = await LoginAsync(client, agent3Email, agent3Password);

        var utcNow = DateTime.UtcNow;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Agent1 (Manager1 team):
            // - Lead A1: Created 2 days ago, Qualified, $1000
            // - Lead A2: Created 15 days ago, Converted, $3000 (also has 3 FollowUps & 2 Activities to verify NO join duplication!)
            // - Lead A3: Created 50 days ago, Lost, $500
            var leadA1 = new Lead
            {
                FirstName = "Alpha",
                LastName = "One",
                Email = $"a1_{Guid.NewGuid():N}@lead.test",
                Status = LeadStatus.Qualified,
                EstimatedValue = 1000m,
                AssignedAgentId = agent1Auth.UserId,
                CreatedAt = utcNow.AddDays(-2)
            };
            var leadA2 = new Lead
            {
                FirstName = "Alpha",
                LastName = "Two",
                Email = $"a2_{Guid.NewGuid():N}@lead.test",
                Status = LeadStatus.Converted,
                IsConverted = true,
                ConvertedAt = utcNow.AddDays(-10),
                EstimatedValue = 3000m,
                AssignedAgentId = agent1Auth.UserId,
                CreatedAt = utcNow.AddDays(-15)
            };
            var leadA3 = new Lead
            {
                FirstName = "Alpha",
                LastName = "Three",
                Email = $"a3_{Guid.NewGuid():N}@lead.test",
                Status = LeadStatus.Lost,
                EstimatedValue = 500m,
                AssignedAgentId = agent1Auth.UserId,
                CreatedAt = utcNow.AddDays(-50)
            };

            // Agent2 (Manager1 team, inactive): 1 open lead ($2000) created 3 days ago
            var leadB1 = new Lead
            {
                FirstName = "Beta",
                LastName = "One",
                Email = $"b1_{Guid.NewGuid():N}@lead.test",
                Status = LeadStatus.New,
                EstimatedValue = 2000m,
                AssignedAgentId = agent2UserId,
                CreatedAt = utcNow.AddDays(-3)
            };

            // Agent3 (Manager2 team): 1 converted lead ($7000) created 1 day ago
            // Plus a historical LeadAssignment where Manager1 assigned it earlier (must NOT grant Manager1 visibility!)
            var leadC1 = new Lead
            {
                FirstName = "Gamma",
                LastName = "One",
                Email = $"c1_{Guid.NewGuid():N}@lead.test",
                Status = LeadStatus.Converted,
                IsConverted = true,
                ConvertedAt = utcNow.AddDays(-1),
                EstimatedValue = 7000m,
                AssignedAgentId = agent3Auth.UserId,
                CreatedAt = utcNow.AddDays(-1)
            };

            // Unassigned agent: 1 open lead ($4000) created 1 day ago (visible ONLY to SuperAdmin and that agent)
            var leadU1 = new Lead
            {
                FirstName = "Unassigned",
                LastName = "Lead",
                Email = $"u1_{Guid.NewGuid():N}@lead.test",
                Status = LeadStatus.Proposal,
                EstimatedValue = 4000m,
                AssignedAgentId = unassignedUserId,
                CreatedAt = utcNow.AddDays(-1)
            };

            db.Leads.AddRange(leadA1, leadA2, leadA3, leadB1, leadC1, leadU1);

            // Historical LeadAssignment by Manager1 to Agent3 (must NOT be used to infer Manager1 team membership).
            db.LeadAssignments.Add(new LeadAssignment
            {
                Lead = leadC1,
                AssignedToUserId = agent3Auth.UserId,
                AssignedByUserId = manager1Auth.UserId,
                Reason = "Historical cross-team test"
            });

            db.Customers.AddRange(
                new Customer { FullName = "Alpha Two Customer", Email = $"ca2_{Guid.NewGuid():N}@cust.test", OriginLead = leadA2, AssignedAgentId = agent1Auth.UserId },
                new Customer { FullName = "Gamma Customer", Email = $"cc1_{Guid.NewGuid():N}@cust.test", OriginLead = leadC1, AssignedAgentId = agent3Auth.UserId }
            );

            // Agent1 FollowUps:
            // 1) Pending future -> PendingUpcoming (1)
            // 2) Pending in the past -> Overdue (1)
            // 3) Explicitly Overdue -> Overdue (2)
            // 4) Completed -> Neither pending nor overdue
            db.FollowUps.AddRange(
                new FollowUp { Lead = leadA2, AssignedAgentId = agent1Auth.UserId, Title = "Future check-in", Status = FollowUpStatus.Pending, ScheduledAt = utcNow.AddDays(2) },
                new FollowUp { Lead = leadA2, AssignedAgentId = agent1Auth.UserId, Title = "Missed pending call", Status = FollowUpStatus.Pending, ScheduledAt = utcNow.AddHours(-3) },
                new FollowUp { Lead = leadA1, AssignedAgentId = agent1Auth.UserId, Title = "Marked overdue", Status = FollowUpStatus.Overdue, ScheduledAt = utcNow.AddDays(-1) },
                new FollowUp { Lead = leadA2, AssignedAgentId = agent1Auth.UserId, Title = "Done call", Status = FollowUpStatus.Completed, ScheduledAt = utcNow.AddDays(-2), CompletedAt = utcNow.AddDays(-2) },
                new FollowUp { Lead = leadC1, AssignedAgentId = agent3Auth.UserId, Title = "Agent3 future", Status = FollowUpStatus.Pending, ScheduledAt = utcNow.AddDays(1) }
            );

            db.Activities.AddRange(
                new Activity { Lead = leadA2, PerformedByUserId = agent1Auth.UserId, Subject = "Agent1 Note 1", OccurredAt = utcNow.AddDays(-1) },
                new Activity { Lead = leadA2, PerformedByUserId = agent1Auth.UserId, Subject = "Agent1 Note 2", OccurredAt = utcNow.AddHours(-6) },
                new Activity { Lead = leadC1, PerformedByUserId = agent3Auth.UserId, Subject = "Agent3 Secret Note", OccurredAt = utcNow.AddHours(-1) }
            );

            await db.SaveChangesAsync();
        }

        // 1. Cross-role endpoint authorization (403 checks)
        Assert.Equal(HttpStatusCode.Forbidden, (await GetRawAsync(client, "/api/v1/dashboard/superadmin", manager1Auth.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetRawAsync(client, "/api/v1/dashboard/superadmin", agent1Auth.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetRawAsync(client, "/api/v1/dashboard/manager", agent1Auth.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetRawAsync(client, "/api/v1/dashboard/manager", superAuth.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetRawAsync(client, "/api/v1/dashboard/sales-agent", manager1Auth.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetRawAsync(client, "/api/v1/dashboard/sales-agent", superAuth.AccessToken)).StatusCode);

        // Invalid range query param -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await GetRawAsync(client, "/api/v1/dashboard/overview?range=hackedRange", superAuth.AccessToken)).StatusCode);

        // 2. Spoofed query parameters cannot elevate or switch Agent1 to another user's or Admin's view
        var agent1Last30 = await GetOverviewAsync(
            client,
            agent1Auth.AccessToken,
            $"/api/v1/dashboard/overview?range=last30Days&userId={agent3Auth.UserId}&role=SuperAdmin");

        Assert.Equal(RoleNames.SalesAgent, agent1Last30.Role);
        Assert.Null(agent1Last30.SuperAdmin);
        Assert.Null(agent1Last30.Manager);
        Assert.NotNull(agent1Last30.SalesAgent);

        // Agent1 in last30Days sees ONLY Lead A1 (Qualified) and Lead A2 (Converted), NOT Lead A3 (-50d) and NOT Agent2/Agent3/Unassigned
        Assert.Equal(2, agent1Last30.SalesAgent.MyTotalLeads);
        Assert.Equal(1, agent1Last30.SalesAgent.MyOpenLeads);
        Assert.Equal(1, agent1Last30.SalesAgent.MyConvertedLeads);
        Assert.Equal(0, agent1Last30.SalesAgent.MyLostLeads);
        Assert.Equal(1, agent1Last30.SalesAgent.MyCustomers);
        Assert.Equal(1, agent1Last30.SalesAgent.MyPendingFollowUps);
        Assert.Equal(2, agent1Last30.SalesAgent.MyOverdueFollowUps);
        Assert.Equal(1000m, agent1Last30.SalesAgent.MyPerformance.OpenEstimatedValue);
        Assert.Equal(3000m, agent1Last30.SalesAgent.MyPerformance.ConvertedEstimatedValue);
        Assert.Equal(50m, agent1Last30.SalesAgent.MyPerformance.ConversionRatePercent);
        Assert.DoesNotContain(agent1Last30.SalesAgent.RecentPersonalActivities, a => a.Subject.Contains("Agent3"));

        // Date filter check: last7Days excludes Lead A2 (-15 days)
        var agent1Last7 = await GetOverviewAsync(client, agent1Auth.AccessToken, "/api/v1/dashboard/overview?range=last7Days");
        Assert.Equal(1, agent1Last7.SalesAgent!.MyTotalLeads);
        Assert.Equal(1, agent1Last7.SalesAgent.MyOpenLeads);
        Assert.Equal(0, agent1Last7.SalesAgent.MyConvertedLeads);

        // Date filter check: last90Days includes Lead A1, A2, A3
        var agent1Last90 = await GetOverviewAsync(client, agent1Auth.AccessToken, "/api/v1/dashboard/overview?range=last90Days");
        Assert.Equal(3, agent1Last90.SalesAgent!.MyTotalLeads);
        Assert.Equal(1, agent1Last90.SalesAgent.MyLostLeads);

        // 3. Manager1 sees ONLY Agent1 and Agent2 (TeamSize=2, Active=1), NOT Agent3 (Manager2's team) or AgentUnassigned
        var mgr1Resp = await GetOverviewAsync(client, manager1Auth.AccessToken, "/api/v1/dashboard/overview?range=last30Days");
        Assert.Equal(RoleNames.Manager, mgr1Resp.Role);
        Assert.NotNull(mgr1Resp.Manager);
        Assert.Equal(2, mgr1Resp.Manager.TeamSize);
        Assert.Equal(1, mgr1Resp.Manager.ActiveSalesAgents);
        Assert.Equal(3, mgr1Resp.Manager.TotalTeamLeads); // A1 + A2 + B1
        Assert.Equal(2, mgr1Resp.Manager.OpenLeads);
        Assert.Equal(1, mgr1Resp.Manager.ConvertedLeads);
        Assert.Equal(1, mgr1Resp.Manager.TotalTeamCustomers);
        Assert.Equal(1, mgr1Resp.Manager.PendingFollowUps);
        Assert.Equal(2, mgr1Resp.Manager.OverdueFollowUps);
        Assert.Equal(3000m, mgr1Resp.Manager.TeamPerformance.OpenEstimatedValue);
        Assert.Equal(3000m, mgr1Resp.Manager.TeamPerformance.ConvertedEstimatedValue);
        Assert.DoesNotContain(mgr1Resp.Manager.RecentTeamActivities, a => a.Subject.Contains("Agent3"));

        // 4. Manager2 sees ONLY Agent3
        var mgr2Resp = await GetOverviewAsync(client, manager2Auth.AccessToken, "/api/v1/dashboard/overview?range=last30Days");
        Assert.Equal(1, mgr2Resp.Manager!.TeamSize);
        Assert.Equal(1, mgr2Resp.Manager.TotalTeamLeads);
        Assert.Equal(7000m, mgr2Resp.Manager.TeamPerformance.ConvertedEstimatedValue);
        Assert.Equal(100m, mgr2Resp.Manager.TeamPerformance.ConversionRatePercent);

        // 5. SuperAdmin sees organization-wide totals across all teams + unassigned agent
        var superResp = await GetOverviewAsync(client, superAuth.AccessToken, "/api/v1/dashboard/overview?range=last30Days");
        Assert.NotNull(superResp.SuperAdmin);
        Assert.Equal(7, superResp.SuperAdmin.TotalUsers); // SA + Mgr1 + Mgr2 + 4 Agents
        Assert.Equal(6, superResp.SuperAdmin.ActiveUsers); // Agent2 inactive
        Assert.Equal(2, superResp.SuperAdmin.TotalManagers);
        Assert.Equal(4, superResp.SuperAdmin.TotalSalesAgents);
        Assert.Equal(1, superResp.SuperAdmin.UnassignedSalesAgents);
        Assert.Equal(5, superResp.SuperAdmin.TotalLeads); // A1, A2, B1, C1, U1 (A3 is -50 days)
        Assert.Equal(3, superResp.SuperAdmin.OpenLeads);
        Assert.Equal(2, superResp.SuperAdmin.ConvertedLeads);
        Assert.Equal(2, superResp.SuperAdmin.TotalCustomers);
        Assert.Equal(2, superResp.SuperAdmin.PendingFollowUps);
        Assert.Equal(2, superResp.SuperAdmin.OverdueFollowUps);
        Assert.Equal(10000m, superResp.SuperAdmin.SalesPerformance.ConvertedEstimatedValue);
    }

    private HttpClient CreateClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        HandleCookies = false
    });

    private async Task<AuthResponse> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = email,
            Password = password
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(payload);
        return payload;
    }

    private static async Task<HttpResponseMessage> GetRawAsync(HttpClient client, string path, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(request);
    }

    private static async Task<DashboardOverviewResponse> GetOverviewAsync(HttpClient client, string accessToken, string path)
    {
        var response = await GetRawAsync(client, path, accessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<DashboardOverviewResponse>();
        Assert.NotNull(payload);
        return payload;
    }

    private async Task<(Guid UserId, string Email, string Password)> CreateUserAsync(
        string fullName,
        string roleName,
        Guid? managerId,
        bool isActive = true)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"user_{Guid.NewGuid():N}@test.local";
        var password = $"Usr!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#4";

        var user = new ApplicationUser
        {
            FullName = fullName,
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            IsActive = isActive,
            ManagerId = managerId
        };

        var createResult = await userManager.CreateAsync(user, password);
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(e => e.Description)));

        var roleResult = await userManager.AddToRoleAsync(user, roleName);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(e => e.Description)));

        return (user.Id, email, password);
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
}
