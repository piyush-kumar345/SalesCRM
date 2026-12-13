using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SalesCRM.Domain.Entities;
using SalesCRM.Domain.Enums;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.IntegrationTests;

public class DatabaseFoundationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public DatabaseFoundationTests(WebApplicationFactory<Program> factory)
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

    [Fact]
    public async Task HealthEndpoint_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", body);
        Assert.Contains("SalesCRM.API", body);
    }

    [Fact]
    public async Task SwaggerEndpoint_ReturnsOpenApiDocument()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("SalesCRM API", body);
    }

    [Fact]
    public async Task AppDbContext_CanConnectAndHasNoPendingMigrations()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var canConnect = await dbContext.Database.CanConnectAsync();
        var pendingMigrations = await dbContext.Database.GetPendingMigrationsAsync();

        Assert.True(canConnect);
        Assert.Empty(pendingMigrations);
    }

    [Fact]
    public async Task AppDbContext_PersistsFullEntityGraph_InsideRolledBackTransaction()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var role = new Role($"TestRole_{Guid.NewGuid():N}")
        {
            NormalizedName = $"TESTROLE_{Guid.NewGuid():N}"
        };

        var managerEmail = $"manager_{Guid.NewGuid():N}@example.test";
        var manager = new ApplicationUser
        {
            FullName = "Test Manager",
            Email = managerEmail,
            NormalizedEmail = managerEmail.ToUpperInvariant(),
            UserName = managerEmail,
            NormalizedUserName = managerEmail.ToUpperInvariant()
        };

        var agentEmail = $"agent_{Guid.NewGuid():N}@example.test";
        var agent = new ApplicationUser
        {
            FullName = "Test Agent",
            Email = agentEmail,
            NormalizedEmail = agentEmail.ToUpperInvariant(),
            UserName = agentEmail,
            NormalizedUserName = agentEmail.ToUpperInvariant()
        };

        var lead = new Lead
        {
            FirstName = "Sample",
            LastName = "Lead",
            Email = $"lead_{Guid.NewGuid():N}@example.test",
            EstimatedValue = 12500.50m,
            Status = LeadStatus.Qualified,
            AssignedAgent = agent
        };

        var assignment = new LeadAssignment
        {
            Lead = lead,
            AssignedToUser = agent,
            AssignedByUser = manager,
            Reason = "Initial test assignment"
        };

        var followUp = new FollowUp
        {
            Lead = lead,
            AssignedAgent = agent,
            Title = "Discovery call",
            Type = FollowUpType.Call,
            Status = FollowUpStatus.Pending,
            ScheduledAt = DateTime.UtcNow.AddDays(1)
        };

        var activity = new Activity
        {
            Lead = lead,
            PerformedByUser = agent,
            Type = ActivityType.Note,
            Subject = "Initial qualification note"
        };

        var customer = new Customer
        {
            FullName = "Sample Lead",
            Email = $"customer_{Guid.NewGuid():N}@example.test",
            OriginLead = lead,
            AssignedAgent = agent
        };

        var auditLog = new AuditLog
        {
            User = manager,
            Action = "TestAction",
            EntityName = nameof(Lead),
            EntityId = lead.Id.ToString()
        };

        dbContext.Roles.Add(role);
        dbContext.Users.AddRange(manager, agent);
        dbContext.UserRoles.AddRange(
            new IdentityUserRole<Guid> { UserId = manager.Id, RoleId = role.Id },
            new IdentityUserRole<Guid> { UserId = agent.Id, RoleId = role.Id });
        dbContext.Leads.Add(lead);
        dbContext.LeadAssignments.Add(assignment);
        dbContext.FollowUps.Add(followUp);
        dbContext.Activities.Add(activity);
        dbContext.Customers.Add(customer);
        dbContext.AuditLogs.Add(auditLog);

        await dbContext.SaveChangesAsync();

        var savedLead = await dbContext.Leads
            .Include(l => l.AssignedAgent)
            .Include(l => l.ConvertedCustomer)
            .Include(l => l.Assignments)
            .Include(l => l.FollowUps)
            .Include(l => l.Activities)
            .SingleAsync(l => l.Id == lead.Id);

        Assert.Equal(agent.Id, savedLead.AssignedAgentId);
        Assert.NotNull(savedLead.ConvertedCustomer);
        Assert.Single(savedLead.Assignments);
        Assert.Single(savedLead.FollowUps);
        Assert.Single(savedLead.Activities);

        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task AppDbContext_EnforcesRestrictiveDeleteBehavior_InsideRolledBackTransaction()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var agentEmail = $"bound_{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser
        {
            FullName = "Bound Agent",
            Email = agentEmail,
            NormalizedEmail = agentEmail.ToUpperInvariant(),
            UserName = agentEmail,
            NormalizedUserName = agentEmail.ToUpperInvariant()
        };

        var lead = new Lead
        {
            FirstName = "Bound",
            LastName = "Lead",
            Email = $"boundlead_{Guid.NewGuid():N}@example.test",
            AssignedAgent = user
        };

        dbContext.Users.Add(user);
        dbContext.Leads.Add(lead);
        await dbContext.SaveChangesAsync();

        // Clear tracked entities so SQL Server enforces the Restrict/NO ACTION FK constraint directly.
        var concurrencyStamp = user.ConcurrencyStamp;
        dbContext.ChangeTracker.Clear();
        dbContext.Users.Remove(new ApplicationUser
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            ConcurrencyStamp = concurrencyStamp
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());

        await transaction.RollbackAsync();
    }
}
