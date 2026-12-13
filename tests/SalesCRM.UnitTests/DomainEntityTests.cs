using System.Reflection;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Domain.Enums;

namespace SalesCRM.UnitTests;

public class DomainEntityTests
{
    [Fact]
    public void DomainAssembly_ShouldNotDependOnInfrastructureApiOrEfCore()
    {
        var referencedAssemblies = typeof(Lead).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToList();

        Assert.DoesNotContain("SalesCRM.Infrastructure", referencedAssemblies);
        Assert.DoesNotContain("SalesCRM.API", referencedAssemblies);
        Assert.DoesNotContain("SalesCRM.Application", referencedAssemblies);
        Assert.DoesNotContain(referencedAssemblies, name =>
            name is not null && name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RoleNames_ShouldDefineApprovedThreeRoles()
    {
        Assert.Equal("SuperAdmin", RoleNames.SuperAdmin);
        Assert.Equal("Manager", RoleNames.Manager);
        Assert.Equal("SalesAgent", RoleNames.SalesAgent);
    }

    [Fact]
    public void Entities_ShouldInitializeGuidKeysAndDefaults()
    {
        var role = new Role { Name = RoleNames.SalesAgent, NormalizedName = "SALESAGENT" };
        var user = new ApplicationUser { FullName = "Test Agent", Email = "agent@example.com", RoleId = role.Id };
        var lead = new Lead { FirstName = "Jane", LastName = "Doe", Email = "jane@example.com" };

        Assert.NotEqual(Guid.Empty, role.Id);
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.NotEqual(Guid.Empty, lead.Id);
        Assert.True(user.IsActive);
        Assert.False(lead.IsConverted);
        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.Equal(LeadSource.Website, lead.Source);
        Assert.NotNull(lead.FollowUps);
        Assert.NotNull(lead.Activities);
        Assert.NotNull(lead.Assignments);
    }
}
