using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IEmployeeRepository
{
    Task<Employee> AddAsync(
        Employee employee,
        CancellationToken cancellationToken);
    Task<Employee?> GetByIdAsync(
    Guid id,
    CancellationToken cancellationToken);

    Task UpdateAsync(
    Employee employee,
    CancellationToken cancellationToken);

    Task<(List<Employee> Employees, int TotalCount)> GetPagedAsync(
    int pageNumber,
    int pageSize,
    string? searchTerm,
    CancellationToken cancellationToken);
}