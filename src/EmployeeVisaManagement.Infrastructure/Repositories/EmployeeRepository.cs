using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Exceptions;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Globalization;
using System.Text.Json.Nodes;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public class EmployeeRepository(ApplicationDbContext context) : IEmployeeRepository
{
    private const long EmployeeIdSequenceLockKey = 2026120101;

    public async Task<Employee> AddAsync(
        Employee employee,
        CancellationToken cancellationToken)
    {
        await context.Employees.AddAsync(employee, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return employee;
    }

    public async Task<Employee> AddWithAuditAsync(
        Employee employee,
        AuditLog auditLog,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({EmployeeIdSequenceLockKey})",
                cancellationToken);

            var highestExistingId = await GetHighestGeneratedEmployeeIdNumberAsync(cancellationToken);
            var suppliedIdNumber = TryGetGeneratedEmployeeIdNumber(employee.EmployeeId, out var parsedId)
                ? parsedId
                : 0;
            await AdvanceEmployeeIdSequenceAsync(
                Math.Max(highestExistingId, suppliedIdNumber),
                cancellationToken);

            if (string.IsNullOrWhiteSpace(employee.EmployeeId))
            {
                var employeeIdNumber = await context.Database
                    .SqlQuery<long>($"SELECT nextval('public.\"EmployeeIdSequence\"') AS \"Value\"")
                    .SingleAsync(cancellationToken);
                employee.EmployeeId = $"HGL{employeeIdNumber}";
                auditLog.Changes = SetCreatedEmployeeId(auditLog.Changes, employee.EmployeeId);
            }

            auditLog.EntityId = employee.EmployeeId;
            await context.Employees.AddAsync(employee, cancellationToken);
            await context.AuditLogs.AddAsync(auditLog, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return employee;
        }
        catch (DbUpdateException exception) when (IsEmployeeIdUniqueViolation(exception))
        {
            context.Entry(employee).State = EntityState.Detached;
            context.Entry(auditLog).State = EntityState.Detached;
            throw new EmployeeIdConflictException();
        }
    }

    private Task<long> GetHighestGeneratedEmployeeIdNumberAsync(CancellationToken cancellationToken) =>
        context.Database.SqlQuery<long>(
                $"""
                SELECT COALESCE(MAX(
                    CASE
                        WHEN "EmployeeId" ~ '^HGL[0-9]+$' THEN
                            CASE
                                WHEN SUBSTRING("EmployeeId" FROM 4)::numeric <= 9223372036854775807
                                THEN SUBSTRING("EmployeeId" FROM 4)::numeric
                            END
                    END
                ), 0)::bigint AS "Value"
                FROM public."Employees"
                """)
            .SingleAsync(cancellationToken);

    private Task<long> AdvanceEmployeeIdSequenceAsync(long target, CancellationToken cancellationToken)
    {
        if (target <= 0)
            return Task.FromResult(0L);

        return context.Database.SqlQuery<long>(
                $"""
                SELECT CASE
                    WHEN {target} > last_value OR ({target} = last_value AND NOT is_called)
                    THEN setval(
                        'public."EmployeeIdSequence"'::regclass,
                        GREATEST(last_value, {target}),
                        true)
                    ELSE last_value
                END AS "Value"
                FROM public."EmployeeIdSequence"
                """)
            .SingleAsync(cancellationToken);
    }

    private static bool TryGetGeneratedEmployeeIdNumber(string employeeId, out long number)
    {
        number = 0;
        return employeeId.StartsWith("HGL", StringComparison.Ordinal) &&
            long.TryParse(
                employeeId.AsSpan(3),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out number);
    }

    private static bool IsEmployeeIdUniqueViolation(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_Employees_EmployeeId"
        };

    private static string? SetCreatedEmployeeId(string? changes, string employeeId)
    {
        if (string.IsNullOrWhiteSpace(changes))
            return changes;

        var root = JsonNode.Parse(changes);
        if (root is null)
            return changes;

        ReplaceEmptyEmployeeId(root, employeeId);
        return root.ToJsonString();
    }

    private static void ReplaceEmptyEmployeeId(JsonNode? node, string employeeId)
    {
        if (node is JsonObject jsonObject)
        {
            foreach (var (key, value) in jsonObject.ToList())
            {
                if (key.Equals("EmployeeId", StringComparison.OrdinalIgnoreCase) &&
                    value is JsonValue jsonValue &&
                    jsonValue.TryGetValue<string>(out var existingId) &&
                    string.IsNullOrWhiteSpace(existingId))
                {
                    jsonObject[key] = employeeId;
                    continue;
                }

                ReplaceEmptyEmployeeId(value, employeeId);
            }
        }
        else if (node is JsonArray jsonArray)
        {
            foreach (var value in jsonArray)
                ReplaceEmptyEmployeeId(value, employeeId);
        }
    }

    public async Task<Employee?> GetByIdAsync(
    Guid id,
    CancellationToken cancellationToken)
    {
        return await context.Employees
            .FirstOrDefaultAsync(
                employee => employee.Id == id,
                cancellationToken);
    }

    public Task<Employee?> GetByIdIncludingArchivedAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return context.Employees
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(employee => employee.Id == id, cancellationToken);
    }

    public Task<List<Employee>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        return context.Employees
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public Task<List<Employee>> GetAllIncludingArchivedAsync(
        CancellationToken cancellationToken)
    {
        return context.Employees
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        Employee employee,
        CancellationToken cancellationToken)
    {
        context.Employees.Update(employee);

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateWithAuditAsync(
        Employee employee,
        AuditLog auditLog,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Employees.Update(employee);
        await context.AuditLogs.AddAsync(auditLog, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<(List<Employee> Employees, int TotalCount)> GetPagedAsync(
    int pageNumber,
    int pageSize,
    string? searchTerm,
    PermitStatus? permitStatus,
    PermitExpiryRange? expiryRange,
    DateOnly today,
    CancellationToken cancellationToken)
    {
        var query = context.Employees.AsNoTracking();

        query = permitStatus switch
        {
            PermitStatus.Active => query.Where(employee => employee.PermitExpiryDate >= today),
            PermitStatus.Expired => query.Where(employee => employee.PermitExpiryDate < today),
            PermitStatus.NotSet => query.Where(employee => employee.PermitExpiryDate == null),
            null => query,
            _ => query
        };

        var expiryRangeFrom = expiryRange switch
        {
            PermitExpiryRange.Days1To14 => today.AddDays(1),
            PermitExpiryRange.Days15To30 => today.AddDays(15),
            PermitExpiryRange.Days31To60 => today.AddDays(31),
            _ => (DateOnly?)null
        };
        var expiryRangeTo = expiryRange switch
        {
            PermitExpiryRange.Days1To14 => today.AddDays(14),
            PermitExpiryRange.Days15To30 => today.AddDays(30),
            PermitExpiryRange.Days31To60 => today.AddDays(60),
            _ => (DateOnly?)null
        };
        if (expiryRangeFrom.HasValue)
            query = query.Where(employee =>
                employee.PermitExpiryDate >= expiryRangeFrom &&
                employee.PermitExpiryDate <= expiryRangeTo);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var search = searchTerm.Trim();

            query = query.Where(employee =>
                EF.Functions.ILike(employee.FullName, $"%{search}%"));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var employees = await query
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (employees, totalCount);
    }

    public async Task<(List<ArchivedEmployeeDto> Employees, int TotalCount)> GetArchivedPagedAsync(
        int pageNumber,
        int pageSize,
        string? searchTerm,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var query = context.Employees
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(employee => employee.ArchivedAt != null);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var search = searchTerm.Trim();
            query = query.Where(employee =>
                EF.Functions.ILike(employee.FullName, $"%{search}%"));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await (
                from employee in query
                join user in context.Users.AsNoTracking()
                    on employee.ArchivedByUserId equals user.Id into users
                from user in users.DefaultIfEmpty()
                orderby employee.FullName, employee.Id
                select new { Employee = employee, User = user })
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var employees = rows.Select(row =>
        {
            var employee = row.Employee;
            var user = row.User;
            var archivedByName = user is null
                ? "Unknown user"
                : !string.IsNullOrWhiteSpace(user.FullName)
                    ? user.FullName
                    : !string.IsNullOrWhiteSpace(user.Email)
                        ? user.Email
                        : user.UserName ?? "Unknown user";

            return new ArchivedEmployeeDto
            {
                Id = employee.Id,
                EmployeeId = employee.EmployeeId,
                FullName = employee.FullName,
                Sex = employee.Sex,
                PermitType = employee.PermitType,
                PermitExpiryDate = employee.PermitExpiryDate,
                PermitStatus = PermitStatusResolver.Resolve(employee.PermitExpiryDate, today),
                Subsidiary = employee.Subsidiary,
                RenewalDecision = employee.RenewalDecision,
                Qualifications = employee.Qualifications,
                CreatedByUserId = employee.CreatedByUserId,
                CreatedAt = employee.CreatedAt,
                UpdatedAt = employee.UpdatedAt,
                UpdatedByUserId = employee.UpdatedByUserId,
                ArchivedAt = employee.ArchivedAt!.Value,
                ArchivedByName = archivedByName
            };
        }).ToList();

        return (employees, totalCount);
    }

    public async Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var expiryIn14From = today.AddDays(1);
        var expiryIn14To = today.AddDays(14);
        var expiryIn30From = today.AddDays(15);
        var expiryIn30To = today.AddDays(30);
        var expiryIn60From = today.AddDays(31);
        var expiryIn60To = today.AddDays(60);

        return await context.Employees
            .GroupBy(_ => 1)
            .Select(group => new EmployeeDashboardSummaryDto(
                group.Count(),
                group.Count(employee =>
                    employee.PermitExpiryDate.HasValue &&
                    employee.PermitExpiryDate.Value >= today),
                group.Count(employee =>
                    employee.PermitExpiryDate >= expiryIn14From &&
                    employee.PermitExpiryDate <= expiryIn14To),
                group.Count(employee =>
                    employee.PermitExpiryDate >= expiryIn30From &&
                    employee.PermitExpiryDate <= expiryIn30To),
                group.Count(employee =>
                    employee.PermitExpiryDate >= expiryIn60From &&
                    employee.PermitExpiryDate <= expiryIn60To),
                group.Count(employee =>
                    employee.PermitExpiryDate.HasValue &&
                    employee.PermitExpiryDate.Value < today)))
            .SingleOrDefaultAsync(cancellationToken)
            ?? new EmployeeDashboardSummaryDto(0, 0, 0, 0, 0, 0);
    }
}
