using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.CheckEmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.PreviewEmployeeSheetSync;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using Microsoft.Extensions.Logging.Abstractions;

namespace EmployeeVisaManagement.Tests;

public sealed class CheckEmployeeSheetSyncLegacyProposalTests
{
    [Theory]
    [InlineData(EmployeeSheetProposalStatus.PendingReview)]
    [InlineData(EmployeeSheetProposalStatus.NeedsReview)]
    public async Task Existing_open_unmatched_proposal_is_obsoleted_when_new_existing_id_proposal_is_created(
        EmployeeSheetProposalStatus existingStatus)
    {
        var fixture = new Fixture(CreateLegacyProposal("HGL900", existingStatus));

        var result = await fixture.RunCheckAsync();

        Assert.True(result.IsSuccess);
        var legacy = Assert.Single(fixture.Proposals.Proposals, proposal =>
            proposal.Type == EmployeeSheetProposalType.UnmatchedEmployee);
        Assert.Equal(EmployeeSheetProposalStatus.NoLongerApplicable, legacy.Status);

        var replacement = Assert.Single(fixture.Proposals.Proposals, proposal =>
            proposal.Type == EmployeeSheetProposalType.NewEmployeeWithExistingId);
        Assert.Equal(EmployeeSheetProposalStatus.PendingReview, replacement.Status);
        Assert.Equal("HGL900", replacement.EmployeeId);
        Assert.Single(GetOpenProposals(fixture.Proposals.Proposals, "HGL900"));
    }

    [Fact]
    public async Task Repeated_sync_checks_keep_only_one_open_proposal_for_employee_id()
    {
        var fixture = new Fixture(CreateLegacyProposal("HGL900"));

        var firstResult = await fixture.RunCheckAsync();
        var secondResult = await fixture.RunCheckAsync();

        Assert.True(firstResult.IsSuccess);
        Assert.True(secondResult.IsSuccess);
        Assert.Equal(2, fixture.Proposals.Proposals.Count);
        Assert.Single(GetOpenProposals(fixture.Proposals.Proposals, "HGL900"));
        Assert.Single(fixture.Proposals.Proposals, proposal =>
            proposal.Type == EmployeeSheetProposalType.NewEmployeeWithExistingId &&
            proposal.Status == EmployeeSheetProposalStatus.PendingReview);
    }

    private static List<EmployeeSheetProposal> GetOpenProposals(
        IEnumerable<EmployeeSheetProposal> proposals,
        string employeeId) =>
        proposals.Where(proposal =>
                proposal.EmployeeId == employeeId &&
                proposal.Status is EmployeeSheetProposalStatus.PendingReview or
                    EmployeeSheetProposalStatus.NeedsReview)
            .ToList();

    private static EmployeeSheetProposal CreateLegacyProposal(
        string employeeId,
        EmployeeSheetProposalStatus status = EmployeeSheetProposalStatus.PendingReview) => new()
    {
        Id = Guid.NewGuid(),
        Type = EmployeeSheetProposalType.UnmatchedEmployee,
        Status = status,
        ProposalKey = $"UnmatchedEmployee|{employeeId}",
        EmployeeId = employeeId,
        SheetRowNumber = 2,
        SnapshotHash = "old-snapshot",
        ProposedFingerprint = "old-fingerprint",
        DetectedAt = DateTimeOffset.UtcNow,
        LastDetectedAt = DateTimeOffset.UtcNow
    };

    private sealed class Fixture
    {
        private readonly TestSheetsGateway sheets = new();
        private readonly TestEmployeeRepository employees = new();
        private readonly TestSyncRunRepository syncRuns = new();
        private readonly TestLock checkLock = new();
        private readonly PreviewEmployeeSheetSyncHandler comparer;
        private readonly CheckEmployeeSheetSyncHandler handler;

        public Fixture(params EmployeeSheetProposal[] initialProposals)
        {
            Proposals = new TestProposalRepository(initialProposals);
            comparer = new PreviewEmployeeSheetSyncHandler(sheets, employees, checkLock);
            handler = new CheckEmployeeSheetSyncHandler(
                comparer,
                Proposals,
                syncRuns,
                new TestNotifications(),
                NullLogger<CheckEmployeeSheetSyncHandler>.Instance,
                checkLock);
        }

        public TestProposalRepository Proposals { get; }

        public Task<Result<EmployeeSheetSyncPreviewDto>> RunCheckAsync() =>
            handler.Handle(
                new CheckEmployeeSheetSyncCommand(EmployeeSheetSyncTrigger.Manual, "reviewer"),
                CancellationToken.None);
    }

    private sealed class TestProposalRepository(IEnumerable<EmployeeSheetProposal> initialProposals)
        : IEmployeeSheetProposalRepository
    {
        public List<EmployeeSheetProposal> Proposals { get; } = [.. initialProposals];

        public Task<List<EmployeeSheetProposal>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Proposals.ToList());

        public Task<EmployeeSheetProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Proposals.FirstOrDefault(proposal => proposal.Id == id));

        public Task AddAsync(EmployeeSheetProposal proposal, CancellationToken cancellationToken)
        {
            Proposals.Add(proposal);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SaveDecisionWithAuditAsync(
            EmployeeSheetProposal proposal,
            AuditLog auditLog,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class TestEmployeeRepository : IEmployeeRepository
    {
        public Task<Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Employee?>(null);

        public Task<Employee?> GetByIdIncludingArchivedAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Employee?>(null);

        public Task<Employee> AddAsync(Employee employee, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Employee> AddWithAuditAsync(
            Employee employee,
            AuditLog auditLog,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<Employee>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new List<Employee>());

        public Task<List<Employee>> GetAllIncludingArchivedAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new List<Employee>());

        public Task UpdateAsync(Employee employee, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task UpdateWithAuditAsync(
            Employee employee,
            AuditLog auditLog,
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

        public Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
            DateOnly today,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class TestSheetsGateway : IGoogleSheetsGateway
    {
        private static readonly IReadOnlyList<GoogleSheetRow> Rows =
        [
            new(1,
            [
                "EmployeeID", "Name", "Sex", "Permit Type", "Date of Expiry",
                "Educational Qualification", "Applied Under Business Subsidiary", "Decision to Renew"
            ]),
            new(2,
            [
                "HGL900", "Sample Employee", "M", "Employment Permit", "2030-01-31",
                "Bachelor", "Harvest Group", "Renew"
            ])
        ];

        public Task<IReadOnlyList<GoogleSheetRow>> ReadRowsAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Rows);

        public Task WriteEmployeeIdsAsync(
            IReadOnlyCollection<GoogleSheetEmployeeIdWrite> updates,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class TestSyncRunRepository : IEmployeeSheetSyncRunRepository
    {
        public Task AddAndSaveAsync(EmployeeSheetSyncRun run, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<IEmployeeSheetSyncRunTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IEmployeeSheetSyncRunTransaction>(new TestTransaction());

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task RecordFailureAsync(EmployeeSheetSyncRun run, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<List<EmployeeSheetSyncRun>> GetLatestAsync(
            int count,
            CancellationToken cancellationToken) =>
            Task.FromResult(new List<EmployeeSheetSyncRun>());
    }

    private sealed class TestTransaction : IEmployeeSheetSyncRunTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TestNotifications : INotificationService
    {
        public Task NotifySyncFailureAsync(Guid syncRunId, string message, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<VisaExpiryReminderScanResult> ProcessVisaExpiryRemindersAsync(
            DateOnly today,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SendAccountApprovalEmailAsync(
            string userId,
            string recipientEmail,
            string recipientName,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task NotifyAdminHrOfPendingSheetProposalsAsync(
            int proposalCount,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SendPasswordResetEmailAsync(
            string userId,
            string recipientEmail,
            string recipientName,
            string resetToken,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<List<Notification>> GetForUserAsync(
            string userId,
            bool? isRead,
            int count,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> SetReadStateAsync(
            Guid notificationId,
            string userId,
            bool isRead,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> MarkAllReadAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class TestLock : IEmployeeSheetSyncCheckLock
    {
        public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable>(new NoopAsyncDisposable());
    }

    private sealed class NoopAsyncDisposable : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
