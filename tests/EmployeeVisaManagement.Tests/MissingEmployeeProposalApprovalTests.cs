using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposal;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Tests;

public sealed class MissingEmployeeProposalApprovalTests
{
    [Fact]
    public async Task Approving_missing_employee_proposal_archives_employee_and_records_audit()
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = "HGL42",
            FullName = "Sample Employee"
        };
        var proposal = new EmployeeSheetProposal
        {
            Id = Guid.NewGuid(),
            Type = EmployeeSheetProposalType.MissingEmployee,
            Status = EmployeeSheetProposalStatus.PendingReview,
            EmployeeId = employee.EmployeeId,
            EmployeeRecordId = employee.Id,
            DatabaseFingerprint = "snapshot",
            SnapshotHash = "snapshot",
            DetectedAt = DateTimeOffset.UtcNow,
            LastDetectedAt = DateTimeOffset.UtcNow
        };
        var proposals = new TestProposalRepository(proposal);
        var employees = new TestEmployeeRepository(employee);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            sheets: null!,
            new TestSyncCheckLock(),
            sender: null!);

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.Approved, proposal.Status);
        Assert.Equal("reviewer", employee.ArchivedByUserId);
        Assert.NotNull(employee.ArchivedAt);
        Assert.Equal(2, proposals.AuditLogs.Count);
        Assert.Contains(proposals.AuditLogs, log => log.EntityType == "Employee" && log.Action == "Archived");
        Assert.Contains(proposals.AuditLogs, log => log.EntityType == "EmployeeSheetProposal" && log.Action == "Approved");
        Assert.Equal(1, proposals.SaveCount);
    }

    private sealed class TestProposalRepository(EmployeeSheetProposal proposal) : IEmployeeSheetProposalRepository
    {
        public List<AuditLog> AuditLogs { get; } = [];
        public int SaveCount { get; private set; }

        public Task<List<EmployeeSheetProposal>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new List<EmployeeSheetProposal> { proposal });

        public Task<EmployeeSheetProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(id == proposal.Id ? proposal : null);

        public Task AddAsync(EmployeeSheetProposal item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken)
        {
            AuditLogs.Add(auditLog);
            return Task.CompletedTask;
        }

        public Task SaveDecisionWithAuditAsync(
            EmployeeSheetProposal proposal,
            AuditLog auditLog,
            CancellationToken cancellationToken)
        {
            AuditLogs.Add(auditLog);
            return Task.CompletedTask;
        }
    }

    private sealed class TestEmployeeRepository(Employee employee) : IEmployeeRepository
    {
        public Task<Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(id == employee.Id ? employee : null);

        public Task<Employee?> GetByIdIncludingArchivedAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(id == employee.Id ? employee : null);

        public Task<long> GetNextEmployeeIdNumberAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Employee> AddAsync(Employee item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Employee> AddWithAuditAsync(Employee item, AuditLog auditLog, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<Employee>> GetAllAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<Employee>> GetAllIncludingArchivedAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new List<Employee> { employee });

        public Task UpdateAsync(Employee item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UpdateWithAuditAsync(Employee item, AuditLog auditLog, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
            DateOnly today,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<(List<Employee> Employees, int TotalCount)> GetPagedAsync(
            int pageNumber,
            int pageSize,
            string? searchTerm,
            PermitStatus? permitStatus,
            PermitExpiryRange? expiryRange,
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

    private sealed class TestSyncCheckLock : IEmployeeSheetSyncCheckLock
    {
        public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable>(new NoopAsyncDisposable());
    }

    private sealed class NoopAsyncDisposable : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
