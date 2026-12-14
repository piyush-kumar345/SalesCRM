using Microsoft.EntityFrameworkCore;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.Infrastructure.Identity;

/// <summary>
/// Provides read-only SQL Server lookups for Manager-to-SalesAgent hierarchy validation.
/// </summary>
public sealed class UserHierarchyReader(AppDbContext dbContext) : IUserHierarchyReader
{
    public async Task<Guid?> GetAssignedAgentManagerIdAsync(
        Guid agentUserId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from u in dbContext.Users.AsNoTracking()
            join ur in dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.Id == agentUserId && r.Name == RoleNames.SalesAgent
            select u.ManagerId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> IsValidActiveManagerAsync(
        Guid managerUserId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from u in dbContext.Users.AsNoTracking()
            join ur in dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.Id == managerUserId && u.IsActive && r.Name == RoleNames.Manager
            select u.Id)
            .AnyAsync(cancellationToken);
    }

    public async Task<bool> IsSalesAgentAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from u in dbContext.Users.AsNoTracking()
            join ur in dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.Id == userId && r.Name == RoleNames.SalesAgent
            select u.Id)
            .AnyAsync(cancellationToken);
    }
}
