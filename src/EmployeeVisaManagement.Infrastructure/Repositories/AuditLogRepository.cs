using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Application.Features.AuditLogs;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public sealed class AuditLogRepository(ApplicationDbContext context) : IAuditLogRepository
{
    public async Task<(List<AuditLogListItem> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? employeeId, CancellationToken cancellationToken)
    {
        var query = from audit in context.AuditLogs.AsNoTracking()
                    join employee in context.Employees.AsNoTracking()
                        on audit.EntityId equals employee.EmployeeId into employeeMatches
                    from employee in employeeMatches.DefaultIfEmpty()
                    join actor in context.Users.AsNoTracking()
                        on audit.PerformedByUserId equals actor.Id into actorMatches
                    from actor in actorMatches.DefaultIfEmpty()
                    select new { Audit = audit, Employee = employee, ActorName = actor == null ? null : actor.FullName };

        if (!string.IsNullOrWhiteSpace(employeeId))
        {
            var key = employeeId.Trim();
            query = query.Where(item => item.Audit.EntityType == "Employee" &&
                item.Audit.EntityId == key);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.Audit.PerformedAt)
            .ThenByDescending(item => item.Audit.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new AuditLogListItem(
                item.Audit.Id, item.Audit.EntityType, item.Audit.EntityId,
                item.Audit.Action, item.Audit.PerformedByUserId,
                item.ActorName ?? "Unknown user", item.Audit.PerformedAt, item.Audit.Changes))
            .ToListAsync(cancellationToken);

        var userIds = items
            .Select(item => item.PerformedByUserId)
            .Concat(items.SelectMany(item => AuditChangeFormatter.FindUserIds(item.Changes)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var userNames = new Dictionary<string, string>(StringComparer.Ordinal);
        if (userIds.Length > 0)
        {
            var users = await context.Users.AsNoTracking()
                .Where(user => userIds.Contains(user.Id))
                .Select(user => new { user.Id, user.FullName, user.Email, user.UserName })
                .ToListAsync(cancellationToken);

            userNames = users.ToDictionary(
                user => user.Id,
                user => !string.IsNullOrWhiteSpace(user.FullName)
                    ? user.FullName
                    : !string.IsNullOrWhiteSpace(user.Email)
                        ? user.Email
                        : user.UserName ?? user.Id,
                StringComparer.Ordinal);
        }

        var formattedItems = items.Select(item => item with
        {
            PerformedByName = userNames.TryGetValue(item.PerformedByUserId, out var actorName)
                ? actorName
                : string.IsNullOrWhiteSpace(item.PerformedByName)
                    ? "Unknown user"
                    : item.PerformedByName,
            Changes = AuditChangeFormatter.Format(item.Changes, userNames)
        }).ToList();

        return (formattedItems, totalCount);
    }
}
