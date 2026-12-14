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
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.IntegrationTests;

public sealed class DevTestAgentSeederTests
{
    [Fact]
    public async Task ProductionEnvironment_NeverExecutesDevTestAgentSeeder()
    {
        var dbName = $"SalesCRMDb_DevSeedProd_{Guid.NewGuid():N}";
        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var saEmail = $"prod_sa_{Guid.NewGuid():N}@test.local";
        var saPass = $"Sa!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#9";
        var mgrEmail = $"prod_mg_{Guid.NewGuid():N}@test.local";
        var mgrPass = $"Mg!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}@7";
        var agentEmail = $"prod_agent_{Guid.NewGuid():N}@test.local";
        var agentPass = $"Ag!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#5";

        await using var factory = CreateFactory(
            environment: "Production",
            dbName: dbName,
            jwtKey: jwtKey,
            saEmail: saEmail,
            saPass: saPass,
            mgrEmail: mgrEmail,
            mgrPass: mgrPass,
            agentEmail: agentEmail,
            agentPass: agentPass,
            skipStartupSeed: true);

        await MigrateAsync(factory, dbName);

        try
        {
            using var scope = factory.Services.CreateScope();
            var roleAndAdminSeeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
            await roleAndAdminSeeder.SeedAsync(requireAdminsWhenMissing: true);

            var devSeeder = scope.ServiceProvider.GetRequiredService<IDevTestAgentSeeder>();
            // Even when DevSeeding:SalesAgent:Enabled is true, passing non-Development must do nothing.
            await devSeeder.SeedAsync(isDevelopmentEnvironment: false);

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var seededAgent = await userManager.FindByEmailAsync(agentEmail);
            Assert.Null(seededAgent);
        }
        finally
        {
            await DeleteTestDatabaseAsync(factory, dbName);
        }

        // Also verify full Program.cs startup path in Production never creates the dev SalesAgent.
        var dbNameStartup = $"SalesCRMDb_DevSeedProdHost_{Guid.NewGuid():N}";
        await using var prodStartupFactory = CreateFactory(
            environment: "Production",
            dbName: dbNameStartup,
            jwtKey: jwtKey,
            saEmail: saEmail,
            saPass: saPass,
            mgrEmail: mgrEmail,
            mgrPass: mgrPass,
            agentEmail: agentEmail,
            agentPass: agentPass,
            skipStartupSeed: true);

        await MigrateAsync(prodStartupFactory, dbNameStartup);
        try
        {
            // Boot with SkipStartupSeed = false in Production against the migrated test DB.
            var cs = $"Server=Piyush-PC\\SQLEXPRESS;Database={dbNameStartup};Trusted_Connection=True;TrustServerCertificate=True";
            await using var hostFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                b.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = cs,
                        ["SkipStartupSeed"] = "false",
                        ["Jwt:Issuer"] = "SalesCRM.API",
                        ["Jwt:Audience"] = "SalesCRM.Client",
                        ["Jwt:SigningKey"] = jwtKey,
                        ["AdminSeeding:Enabled"] = "true",
                        ["AdminSeeding:SuperAdmin:FullName"] = "Prod SA",
                        ["AdminSeeding:SuperAdmin:Email"] = saEmail,
                        ["AdminSeeding:SuperAdmin:Password"] = saPass,
                        ["AdminSeeding:Manager:FullName"] = "Prod Mgr",
                        ["AdminSeeding:Manager:Email"] = mgrEmail,
                        ["AdminSeeding:Manager:Password"] = mgrPass,
                        ["DevSeeding:SalesAgent:Enabled"] = "true",
                        ["DevSeeding:SalesAgent:FullName"] = "Temp Agent",
                        ["DevSeeding:SalesAgent:Email"] = agentEmail,
                        ["DevSeeding:SalesAgent:Password"] = agentPass,
                        ["DevSeeding:SalesAgent:ManagerEmail"] = mgrEmail
                    });
                });
            });

            using var client = hostFactory.CreateClient();
            using var scope = hostFactory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.NotNull(await userManager.FindByEmailAsync(saEmail));
            Assert.NotNull(await userManager.FindByEmailAsync(mgrEmail));
            Assert.Null(await userManager.FindByEmailAsync(agentEmail));
        }
        finally
        {
            await DeleteTestDatabaseAsync(prodStartupFactory, dbNameStartup);
        }
    }

    [Fact]
    public async Task DevelopmentEnvironment_SeedsTemporarySalesAgentSafelyAndEnforcesIsolation()
    {
        var dbName = $"SalesCRMDb_DevSeedDev_{Guid.NewGuid():N}";
        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var saEmail = $"dev_sa_{Guid.NewGuid():N}@test.local";
        var saPass = $"Sa!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#9";
        var mgrEmail = $"dev_mg_{Guid.NewGuid():N}@test.local";
        var mgrPass = $"Mg!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}@7";
        var agentEmail = $"agent.test_{Guid.NewGuid():N}@salescrm.local";
        var agentPass = $"Ag!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#5";

        await using var factory = CreateFactory(
            environment: "IntegrationTesting",
            dbName: dbName,
            jwtKey: jwtKey,
            saEmail: saEmail,
            saPass: saPass,
            mgrEmail: mgrEmail,
            mgrPass: mgrPass,
            agentEmail: agentEmail,
            agentPass: agentPass,
            skipStartupSeed: true);

        await MigrateAsync(factory, dbName);

        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                var adminSeeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
                await adminSeeder.SeedAsync();

                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var saBefore = await userManager.FindByEmailAsync(saEmail);
                var mgrBefore = await userManager.FindByEmailAsync(mgrEmail);
                var saHashBefore = saBefore!.PasswordHash;
                var mgrHashBefore = mgrBefore!.PasswordHash;

                var devSeeder = scope.ServiceProvider.GetRequiredService<IDevTestAgentSeeder>();
                await devSeeder.SeedAsync(isDevelopmentEnvironment: true);

                var agent = await userManager.FindByEmailAsync(agentEmail);
                Assert.NotNull(agent);
                Assert.True(agent.IsActive);
                Assert.Equal(mgrBefore.Id, agent.ManagerId);
                Assert.True(await userManager.IsInRoleAsync(agent, RoleNames.SalesAgent));

                var agentHashBefore = agent.PasswordHash;

                // Existing SuperAdmin and Manager accounts must remain untouched.
                Assert.Equal(saHashBefore, (await userManager.FindByEmailAsync(saEmail))!.PasswordHash);
                Assert.Equal(mgrHashBefore, (await userManager.FindByEmailAsync(mgrEmail))!.PasswordHash);

                // Re-running DevTestAgentSeeder must not reset password, role, or ManagerId.
                await devSeeder.SeedAsync(isDevelopmentEnvironment: true);
                var agentAfterRepeat = await userManager.FindByEmailAsync(agentEmail);
                Assert.Equal(agentHashBefore, agentAfterRepeat!.PasswordHash);
                Assert.Equal(mgrBefore.Id, agentAfterRepeat.ManagerId);

                // AuditLog written without exposing password or email.
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var audit = await db.AuditLogs
                    .AsNoTracking()
                    .SingleOrDefaultAsync(a => a.Action == "DevTestAgentSeeded" && a.UserId == agent.Id);
                Assert.NotNull(audit);
                Assert.DoesNotContain(agentPass, audit.NewValues ?? string.Empty);
            }

            // Verify login, dashboard isolation, and Manager team metrics via HTTP.
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

            var agentLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
            {
                Email = agentEmail,
                Password = agentPass
            });
            Assert.Equal(HttpStatusCode.OK, agentLogin.StatusCode);
            var agentAuth = await agentLogin.Content.ReadFromJsonAsync<AuthResponse>();
            Assert.NotNull(agentAuth);
            Assert.Equal(RoleNames.SalesAgent, agentAuth.Role);

            using var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
            meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", agentAuth.AccessToken);
            var meResp = await client.SendAsync(meReq);
            Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);

            using var overviewReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/overview?range=last30Days");
            overviewReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", agentAuth.AccessToken);
            var overviewResp = await client.SendAsync(overviewReq);
            Assert.Equal(HttpStatusCode.OK, overviewResp.StatusCode);
            var overview = await overviewResp.Content.ReadFromJsonAsync<DashboardOverviewResponse>();
            Assert.Equal(RoleNames.SalesAgent, overview!.Role);
            Assert.NotNull(overview.SalesAgent);
            Assert.Null(overview.Manager);
            Assert.Null(overview.SuperAdmin);

            // Cross-role access must be forbidden.
            using var mgrOnlyReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/manager");
            mgrOnlyReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", agentAuth.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(mgrOnlyReq)).StatusCode);

            using var saOnlyReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/superadmin");
            saOnlyReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", agentAuth.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(saOnlyReq)).StatusCode);

            // Manager login sees TeamSize = 1 and ActiveSalesAgents = 1.
            var mgrLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
            {
                Email = mgrEmail,
                Password = mgrPass
            });
            Assert.Equal(HttpStatusCode.OK, mgrLogin.StatusCode);
            var mgrAuth = await mgrLogin.Content.ReadFromJsonAsync<AuthResponse>();

            using var mgrDashReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/overview?range=last30Days");
            mgrDashReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", mgrAuth!.AccessToken);
            var mgrOverview = await (await client.SendAsync(mgrDashReq)).Content.ReadFromJsonAsync<DashboardOverviewResponse>();
            Assert.Equal(1, mgrOverview!.Manager!.TeamSize);
            Assert.Equal(1, mgrOverview.Manager.ActiveSalesAgents);
        }
        finally
        {
            await DeleteTestDatabaseAsync(factory, dbName);
        }
    }

    private static WebApplicationFactory<Program> CreateFactory(
        string environment,
        string dbName,
        string jwtKey,
        string saEmail,
        string saPass,
        string mgrEmail,
        string mgrPass,
        string agentEmail,
        string agentPass,
        bool skipStartupSeed)
    {
        var connectionString =
            $"Server=Piyush-PC\\SQLEXPRESS;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True";

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString,
                    ["SkipStartupSeed"] = skipStartupSeed.ToString().ToLowerInvariant(),
                    ["Jwt:Issuer"] = "SalesCRM.API",
                    ["Jwt:Audience"] = "SalesCRM.Client",
                    ["Jwt:SigningKey"] = jwtKey,
                    ["AdminSeeding:Enabled"] = "true",
                    ["AdminSeeding:SuperAdmin:FullName"] = "Test SuperAdmin",
                    ["AdminSeeding:SuperAdmin:Email"] = saEmail,
                    ["AdminSeeding:SuperAdmin:Password"] = saPass,
                    ["AdminSeeding:Manager:FullName"] = "Test Manager",
                    ["AdminSeeding:Manager:Email"] = mgrEmail,
                    ["AdminSeeding:Manager:Password"] = mgrPass,
                    ["DevSeeding:SalesAgent:Enabled"] = "true",
                    ["DevSeeding:SalesAgent:FullName"] = "Temporary SalesAgent",
                    ["DevSeeding:SalesAgent:Email"] = agentEmail,
                    ["DevSeeding:SalesAgent:Password"] = agentPass,
                    ["DevSeeding:SalesAgent:ManagerEmail"] = mgrEmail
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
                    options.UseSqlServer(connectionString, sqlOptions =>
                        sqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));
            });
        });
    }

    private static async Task MigrateAsync(WebApplicationFactory<Program> factory, string expectedDbName)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var actualDbName = dbContext.Database.GetDbConnection().Database;
        if (!string.Equals(actualDbName, expectedDbName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Refusing to migrate unexpected DB '{actualDbName}'.");
        }

        await dbContext.Database.MigrateAsync();
    }

    private static async Task DeleteTestDatabaseAsync(WebApplicationFactory<Program> factory, string expectedDbName)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var actualDbName = dbContext.Database.GetDbConnection().Database;
        if (!string.Equals(actualDbName, expectedDbName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Refusing to delete unexpected DB '{actualDbName}'.");
        }

        await dbContext.Database.EnsureDeletedAsync();
    }
}
