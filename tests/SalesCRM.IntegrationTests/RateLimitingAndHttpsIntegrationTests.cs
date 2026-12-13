using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SalesCRM.Application.DTOs.Auth;
using SalesCRM.Application.Interfaces;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.IntegrationTests;

public sealed class RateLimitingAndHttpsIntegrationTests
{
    private const string RefreshCookieName = "salescrm_refresh_token";

    [Fact]
    public async Task LoginRateLimiting_Returns429AndCannotBeBypassedWithHeaders()
    {
        var dbName = $"SalesCRMDb_RLTest_{Guid.NewGuid():N}";
        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var adminEmail = $"rl_admin_{Guid.NewGuid():N}@test.local";
        var adminPassword = $"Rl!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#5";

        await using var factory = CreateFactory(
            environment: "IntegrationTesting",
            dbName: dbName,
            jwtKey: jwtKey,
            superAdminEmail: adminEmail,
            superAdminPassword: adminPassword,
            loginLimit: 2,
            refreshLimit: 5);

        await MigrateAndSeedAsync(factory);

        try
        {
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

            for (var i = 0; i < 2; i++)
            {
                var ok = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
                {
                    Email = adminEmail,
                    Password = adminPassword
                });
                Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            }

            // 3rd attempt within the window must be rate-limited even if client spoofs X-Forwarded-For / X-Real-IP headers.
            using var spoofedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
            {
                Content = JsonContent.Create(new LoginRequest { Email = adminEmail, Password = adminPassword })
            };
            spoofedRequest.Headers.Add("X-Forwarded-For", "203.0.113.99");
            spoofedRequest.Headers.Add("X-Real-IP", "198.51.100.77");

            var limited = await client.SendAsync(spoofedRequest);

            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.True(limited.Headers.Contains("Retry-After"));
        }
        finally
        {
            await DeleteTestDatabaseAsync(factory, dbName);
        }
    }

    [Fact]
    public async Task RefreshRateLimiting_Returns429WhenLimitExceeded()
    {
        var dbName = $"SalesCRMDb_RLRef_{Guid.NewGuid():N}";
        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var adminEmail = $"rlref_admin_{Guid.NewGuid():N}@test.local";
        var adminPassword = $"Rr!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#6";

        await using var factory = CreateFactory(
            environment: "IntegrationTesting",
            dbName: dbName,
            jwtKey: jwtKey,
            superAdminEmail: adminEmail,
            superAdminPassword: adminPassword,
            loginLimit: 10,
            refreshLimit: 2);

        await MigrateAndSeedAsync(factory);

        try
        {
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
            {
                Email = adminEmail,
                Password = adminPassword
            });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

            var currentCookie = ExtractRefreshCookie(loginResp);

            for (var i = 0; i < 2; i++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
                req.Headers.Add("Cookie", $"{RefreshCookieName}={currentCookie}");
                var resp = await client.SendAsync(req);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
                currentCookie = ExtractRefreshCookie(resp);
            }

            using var thirdRefresh = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
            thirdRefresh.Headers.Add("Cookie", $"{RefreshCookieName}={currentCookie}");
            var limited = await client.SendAsync(thirdRefresh);

            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        }
        finally
        {
            await DeleteTestDatabaseAsync(factory, dbName);
        }
    }

    [Fact]
    public async Task ProductionEnvironment_EnforcesSecureCookiesHstsAndFailsWithoutSecrets()
    {
        var dbName = $"SalesCRMDb_ProdSec_{Guid.NewGuid():N}";
        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var adminEmail = $"prod_sa_{Guid.NewGuid():N}@test.local";
        var adminPassword = $"Pr!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}#8";

        await using var prodFactory = CreateFactory(
            environment: "Production",
            dbName: dbName,
            jwtKey: jwtKey,
            superAdminEmail: adminEmail,
            superAdminPassword: adminPassword,
            loginLimit: 10,
            refreshLimit: 20);

        await MigrateAndSeedAsync(prodFactory);

        try
        {
            using var httpsClient = prodFactory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://api.salescrm.example"),
                HandleCookies = false
            });

            var loginResp = await httpsClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
            {
                Email = adminEmail,
                Password = adminPassword
            });

            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            Assert.True(loginResp.Headers.TryGetValues("Set-Cookie", out var cookies));
            var refreshSetCookie = cookies.Single(c => c.StartsWith($"{RefreshCookieName}=", StringComparison.Ordinal));
            Assert.Contains("httponly", refreshSetCookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", refreshSetCookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", refreshSetCookie, StringComparison.OrdinalIgnoreCase);

            Assert.True(loginResp.Headers.TryGetValues("Strict-Transport-Security", out var hstsValues));
            var hstsHeader = Assert.Single(hstsValues);
            Assert.Contains("max-age=31536000", hstsHeader);
            Assert.Contains("includeSubDomains", hstsHeader);
            Assert.True(loginResp.Headers.Contains("X-Content-Type-Options"));
            Assert.True(loginResp.Headers.Contains("X-Frame-Options"));
        }
        finally
        {
            await DeleteTestDatabaseAsync(prodFactory, dbName);
        }

        // Verify Production startup fails safely if Jwt:SigningKey is missing.
        await using var missingKeyFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        $"Server=Piyush-PC\\SQLEXPRESS;Database=SalesCRMDb_Invalid_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True",
                    ["SkipStartupSeed"] = "true",
                    ["Jwt:SigningKey"] = ""
                });
            });
        });

        Assert.ThrowsAny<OptionsValidationException>(() => missingKeyFactory.CreateClient());
    }

    [Fact]
    public async Task ProductionSeeding_WithoutConfiguredAdmins_FailsSafely()
    {
        var dbName = $"SalesCRMDb_MissingSeed_{Guid.NewGuid():N}";
        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        $"Server=Piyush-PC\\SQLEXPRESS;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True",
                    ["SkipStartupSeed"] = "true",
                    ["Jwt:Issuer"] = "SalesCRM.API",
                    ["Jwt:Audience"] = "SalesCRM.Client",
                    ["Jwt:SigningKey"] = jwtKey
                });
            });
        });

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!string.Equals(dbContext.Database.GetDbConnection().Database, dbName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to operate on non-test database.");
        }

        await dbContext.Database.MigrateAsync();

        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                seeder.SeedAsync(requireAdminsWhenMissing: true));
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
        string superAdminEmail,
        string superAdminPassword,
        int loginLimit,
        int refreshLimit)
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
                    ["SkipStartupSeed"] = "true",
                    ["Jwt:Issuer"] = "SalesCRM.API",
                    ["Jwt:Audience"] = "SalesCRM.Client",
                    ["Jwt:SigningKey"] = jwtKey,
                    ["Jwt:AccessTokenExpirationMinutes"] = "15",
                    ["Jwt:RefreshTokenExpirationDays"] = "7",
                    ["RateLimiting:LoginPermitLimit"] = loginLimit.ToString(),
                    ["RateLimiting:LoginWindowSeconds"] = "60",
                    ["RateLimiting:RefreshPermitLimit"] = refreshLimit.ToString(),
                    ["RateLimiting:RefreshWindowSeconds"] = "60",
                    ["AdminSeeding:Enabled"] = "true",
                    ["AdminSeeding:SuperAdmin:FullName"] = "Test SuperAdmin",
                    ["AdminSeeding:SuperAdmin:Email"] = superAdminEmail,
                    ["AdminSeeding:SuperAdmin:Password"] = superAdminPassword,
                    ["AdminSeeding:Manager:FullName"] = "Test Manager",
                    ["AdminSeeding:Manager:Email"] = $"mgr_{Guid.NewGuid():N}@test.local",
                    ["AdminSeeding:Manager:Password"] = $"Mg!{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}@7"
                });
            });
        });
    }

    private static async Task MigrateAndSeedAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbName = dbContext.Database.GetDbConnection().Database;
        if (!dbName.StartsWith("SalesCRMDb_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Refusing to migrate non-test database '{dbName}'.");
        }

        await dbContext.Database.MigrateAsync();
        var seeder = scope.ServiceProvider.GetRequiredService<IRoleAndAdminSeeder>();
        await seeder.SeedAsync();
    }

    private static async Task DeleteTestDatabaseAsync(WebApplicationFactory<Program> factory, string expectedDbName)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var actualDbName = dbContext.Database.GetDbConnection().Database;
        if (!string.Equals(actualDbName, expectedDbName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Safety guard aborted cleanup: expected '{expectedDbName}', got '{actualDbName}'.");
        }

        await dbContext.Database.EnsureDeletedAsync();
    }

    private static string ExtractRefreshCookie(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var cookies));
        var header = cookies.Single(h => h.StartsWith($"{RefreshCookieName}=", StringComparison.Ordinal));
        var segment = header.Split(';', 2)[0];
        return segment[(RefreshCookieName.Length + 1)..];
    }
}
