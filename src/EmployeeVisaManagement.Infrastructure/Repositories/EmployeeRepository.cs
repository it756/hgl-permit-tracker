using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public class EmployeeRepository(ApplicationDbContext context) : IEmployeeRepository
{
    public Task<long> GetNextEmployeeIdNumberAsync(
        CancellationToken cancellationToken)
    {
        return context.Database
            .SqlQuery<long>($"SELECT nextval('public.\"EmployeeIdSequence\"') AS \"Value\"")
            .SingleAsync(cancellationToken);
    }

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
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Employees.AddAsync(employee, cancellationToken);
        await context.AuditLogs.AddAsync(auditLog, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return employee;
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

    public Task<List<Employee>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        return context.Employees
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
    CancellationToken cancellationToken)
    {
        var query = context.Employees.AsNoTracking();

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

    public async Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var expiryIn60Days = today.AddDays(60);
        var expiryIn30Days = today.AddDays(30);
        var expiryIn14Days = today.AddDays(14);

        return await context.Employees
            .GroupBy(_ => 1)
            .Select(group => new EmployeeDashboardSummaryDto(
                group.Count(),
                group.Count(employee =>
                    employee.PermitExpiryDate.HasValue &&
                    employee.PermitExpiryDate.Value >= today),
                group.Count(employee => employee.PermitExpiryDate == expiryIn60Days),
                group.Count(employee => employee.PermitExpiryDate == expiryIn30Days),
                group.Count(employee => employee.PermitExpiryDate == expiryIn14Days),
                group.Count(employee =>
                    employee.PermitExpiryDate.HasValue &&
                    employee.PermitExpiryDate.Value < today)))
            .SingleOrDefaultAsync(cancellationToken)
            ?? new EmployeeDashboardSummaryDto(0, 0, 0, 0, 0, 0);
    }
}
