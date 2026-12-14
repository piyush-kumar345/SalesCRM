using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace SalesCRM.IntegrationTests;

public class FrontendFoundationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public FrontendFoundationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["SkipStartupSeed"] = "true",
                    ["Jwt:SigningKey"] = "TestOnlySigningKey_Minimum32BytesRequired_2026!"
                });
            });
        });
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/login.html")]
    [InlineData("/dashboard.html")]
    [InlineData("/css/variables.css")]
    [InlineData("/css/auth.css")]
    [InlineData("/css/dashboard.css")]
    [InlineData("/css/responsive.css")]
    [InlineData("/js/api.js")]
    [InlineData("/js/auth.js")]
    [InlineData("/js/charts.js")]
    [InlineData("/js/dashboardData.js")]
    [InlineData("/js/navigation.js")]
    [InlineData("/js/layout.js")]
    [InlineData("/js/router.js")]
    [InlineData("/js/entry.js")]
    [InlineData("/js/login.js")]
    [InlineData("/js/dashboard.js")]
    [InlineData("/pages/superadmin.html")]
    [InlineData("/pages/manager.html")]
    [InlineData("/pages/salesagent.html")]
    [InlineData("/lib/bootstrap/css/bootstrap.min.css")]
    [InlineData("/lib/bootstrap/js/bootstrap.bundle.min.js")]
    [InlineData("/lib/bootstrap-icons/font/bootstrap-icons.min.css")]
    [InlineData("/lib/chartjs/chart.umd.js")]
    public async Task StaticFrontendAssets_ReturnOkWithStrictCsp(string path)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Content-Security-Policy", out var cspValues));
        var csp = Assert.Single(cspValues);
        Assert.Contains("script-src 'self'", csp);
        Assert.DoesNotContain("unsafe-inline", csp);
    }

    [Theory]
    [InlineData("/js/api.js")]
    [InlineData("/js/auth.js")]
    [InlineData("/js/charts.js")]
    [InlineData("/js/dashboardData.js")]
    [InlineData("/js/login.js")]
    [InlineData("/js/dashboard.js")]
    [InlineData("/js/entry.js")]
    [InlineData("/js/router.js")]
    public async Task FrontendAuthScripts_DoNotUsePersistentBrowserStorage(string jsPath)
    {
        using var client = _factory.CreateClient();

        var content = await client.GetStringAsync(jsPath);

        Assert.DoesNotContain("localStorage", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sessionStorage", content, StringComparison.OrdinalIgnoreCase);
    }
}
