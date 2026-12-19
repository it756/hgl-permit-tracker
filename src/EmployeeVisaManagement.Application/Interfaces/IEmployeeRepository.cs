using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Application.DTOs;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IEmployeeRepository
{
    Task<Employee> AddAsync(
        Employee employee,
        CancellationToken cancellationToken);
    Task<Employee> AddWithAuditAsync(
        Employee employee,
        AuditLog auditLog,
        CancellationToken cancellationToken);
    Task<Employee?> GetByIdAsync(
    Guid id,
    CancellationToken cancellationToken);

    Task<Employee?> GetByIdIncludingArchivedAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<List<Employee>> GetAllAsync(
        CancellationToken cancellationToken);

    Task<List<Employee>> GetAllIncludingArchivedAsync(
        CancellationToken cancellationToken);

    Task UpdateAsync(
    Employee employee,
    CancellationToken cancellationToken);
    Task UpdateWithAuditAsync(
        Employee employee,
        AuditLog auditLog,
        CancellationToken cancellationToken);

    Task<(List<Employee> Employees, int TotalCount)> GetPagedAsync(
    int pageNumber,
    int pageSize,
    string? searchTerm,
    PermitStatus? permitStatus,
    PermitExpiryRange? expiryRange,
    DateOnly today,
    CancellationToken cancellationToken);

    Task<(List<ArchivedEmployeeDto> Employees, int TotalCount)> GetArchivedPagedAsync(
        int pageNumber,
        int pageSize,
        string? searchTerm,
        DateOnly today,
        CancellationToken cancellationToken);

    Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
        DateOnly today,
        CancellationToken cancellationToken);
}
