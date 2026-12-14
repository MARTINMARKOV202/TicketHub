using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Services.Common;

namespace TicketHub.Services.Tickets;

/// <summary>
/// Strategy за автоматично разпределяне на нова заявка към служител.
/// Връща Id на служител или null, ако няма свободен.
/// </summary>
public interface IAssignmentStrategy
{
    Task<string?> PickAssigneeAsync(CancellationToken ct = default);
}

/// <summary>
/// Избира активния служител с най-малко незатворени заявки.
/// При равенство – по азбучен ред на името (детерминистично и лесно за тестване).
/// </summary>
public class LeastLoadedAssignmentStrategy : IAssignmentStrategy
{
    private readonly ApplicationDbContext _db;

    public LeastLoadedAssignmentStrategy(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<string?> PickAssigneeAsync(CancellationToken ct = default)
    {
        var agentIds = await UserQueries.UserIdsInRole(_db, Roles.Agent).ToListAsync(ct);
        if (agentIds.Count == 0)
        {
            return null;
        }

        var active = TicketWorkflow.ActiveStatuses;

        var candidates = await _db.Users
            .Where(u => agentIds.Contains(u.Id) && u.IsActive)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                Load = _db.Tickets.Count(t => t.AssigneeId == u.Id && active.Contains(t.Status))
            })
            .ToListAsync(ct);

        return candidates
            .OrderBy(c => c.Load)
            .ThenBy(c => c.FullName)
            .Select(c => c.Id)
            .FirstOrDefault();
    }
}

/// <summary>Помощни заявки за потребители и роли.</summary>
public static class UserQueries
{
    public static IQueryable<string> UserIdsInRole(ApplicationDbContext db, string role) =>
        from ur in db.UserRoles
        join r in db.Roles on ur.RoleId equals r.Id
        where r.Name == role
        select ur.UserId;

    public static IQueryable<string> StaffUserIds(ApplicationDbContext db) =>
        (from ur in db.UserRoles
         join r in db.Roles on ur.RoleId equals r.Id
         where r.Name == Roles.Agent || r.Name == Roles.Admin
         select ur.UserId).Distinct();
}
