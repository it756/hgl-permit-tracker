using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public class EmployeeRepository(ApplicationDbContext context) : IEmployeeRepository
{
    public async Task<Employee> AddAsync(
        Employee employee,
        CancellationToken cancellationToken)
    {
        await context.Employees.AddAsync(employee, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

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

    public async Task UpdateAsync(
        Employee employee,
        CancellationToken cancellationToken)
    {
        context.Employees.Update(employee);

        await context.SaveChangesAsync(cancellationToken);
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
}