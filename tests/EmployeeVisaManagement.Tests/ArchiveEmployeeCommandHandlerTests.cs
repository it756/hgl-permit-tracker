using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.ArchiveEmployee;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UnarchiveEmployee;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Tests;

public sealed class ArchiveEmployeeCommandHandlerTests
{
    [Fact]
    public async Task Archive_employee_sets_archive_metadata_and_writes_audit()
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = "HGL42",
            FullName = "Sample Employee"
        };
        var repository = new TestEmployeeRepository(employee);
        var handler = new ArchiveEmployeeCommandHandler(repository);

        var result = await handler.Handle(
            new ArchiveEmployeeCommand(employee.Id, "reviewer"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        Assert.Equal("reviewer", employee.ArchivedByUserId);
        Assert.NotNull(employee.ArchivedAt);
        Assert.Equal("reviewer", employee.UpdatedByUserId);
        Assert.Equal(employee.ArchivedAt, employee.UpdatedAt);
        Assert.Same(employee, repository.UpdatedEmployee);
        Assert.Equal("Archived", repository.AuditLog?.Action);
        Assert.Equal(employee.EmployeeId, repository.AuditLog?.EntityId);
        Assert.Equal("reviewer", repository.AuditLog?.PerformedByUserId);
    }

    [Fact]
    public async Task Archive_missing_employee_returns_not_found_without_writing_audit()
    {
        var repository = new TestEmployeeRepository(null);
        var handler = new ArchiveEmployeeCommandHandler(repository);

        var result = await handler.Handle(
            new ArchiveEmployeeCommand(Guid.NewGuid(), "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("Employee Not Found", result.Errors);
        Assert.Null(repository.UpdatedEmployee);
        Assert.Null(repository.AuditLog);
    }

    [Fact]
    public async Task Unarchive_employee_clears_archive_metadata_and_writes_audit()
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = "HGL42",
            FullName = "Sample Employee"
        };
        employee.Archive("archiver", DateTimeOffset.UtcNow.AddDays(-1));
        var repository = new TestEmployeeRepository(employee);
        var handler = new UnarchiveEmployeeCommandHandler(repository);

        var result = await handler.Handle(
            new UnarchiveEmployeeCommand(employee.Id, "reviewer"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        Assert.Null(employee.ArchivedAt);
        Assert.Null(employee.ArchivedByUserId);
        Assert.Equal("reviewer", employee.UpdatedByUserId);
        Assert.NotNull(employee.UpdatedAt);
        Assert.Same(employee, repository.UpdatedEmployee);
        Assert.Equal("Unarchived", repository.AuditLog?.Action);
        Assert.Equal(employee.EmployeeId, repository.AuditLog?.EntityId);
        Assert.Equal("reviewer", repository.AuditLog?.PerformedByUserId);
    }

    [Fact]
    public async Task Unarchive_active_employee_returns_conflict_error_without_writing_audit()
    {
        var employee = new Employee { Id = Guid.NewGuid(), EmployeeId = "HGL42" };
        var repository = new TestEmployeeRepository(employee);
        var handler = new UnarchiveEmployeeCommandHandler(repository);

        var result = await handler.Handle(
            new UnarchiveEmployeeCommand(employee.Id, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("Employee is not archived.", result.Errors);
        Assert.Null(repository.UpdatedEmployee);
        Assert.Null(repository.AuditLog);
    }

    [Fact]
    public async Task Unarchive_missing_employee_returns_not_found_without_writing_audit()
    {
        var repository = new TestEmployeeRepository(null);
        var handler = new UnarchiveEmployeeCommandHandler(repository);

        var result = await handler.Handle(
            new UnarchiveEmployeeCommand(Guid.NewGuid(), "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("Employee Not Found", result.Errors);
        Assert.Null(repository.UpdatedEmployee);
        Assert.Null(repository.AuditLog);
    }

    private sealed class TestEmployeeRepository(Employee? employee) : IEmployeeRepository
    {
        public Employee? UpdatedEmployee { get; private set; }
        public AuditLog? AuditLog { get; private set; }

        public Task<Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(employee?.Id == id ? employee : null);

        public Task<Employee?> GetByIdIncludingArchivedAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(employee?.Id == id ? employee : null);

        public Task UpdateWithAuditAsync(
            Employee updatedEmployee,
            AuditLog auditLog,
            CancellationToken cancellationToken)
        {
            UpdatedEmployee = updatedEmployee;
            AuditLog = auditLog;
            return Task.CompletedTask;
        }

        public Task<long> GetNextEmployeeIdNumberAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Employee> AddAsync(Employee item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Employee> AddWithAuditAsync(
            Employee item,
            AuditLog auditLog,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<Employee>> GetAllAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<Employee>> GetAllIncludingArchivedAsync(CancellationToken cancellationToken) =>
            Task.FromResult(employee is null
                ? new List<Employee>()
                : new List<Employee> { employee });

        public Task UpdateAsync(Employee item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
            DateOnly today,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(List<Employee> Employees, int TotalCount)> GetPagedAsync(
            int pageNumber,
            int pageSize,
            string? searchTerm,
            EmployeeVisaManagement.Domain.Enums.PermitStatus? permitStatus,
            EmployeeVisaManagement.Domain.Enums.PermitExpiryRange? expiryRange,
            DateOnly today,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(List<ArchivedEmployeeDto> Employees, int TotalCount)> GetArchivedPagedAsync(
            int pageNumber,
            int pageSize,
            string? searchTerm,
            DateOnly today,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
