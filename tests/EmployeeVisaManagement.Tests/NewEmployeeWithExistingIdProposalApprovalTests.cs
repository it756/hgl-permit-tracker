using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposal;
using EmployeeVisaManagement.Application.Exceptions;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EmployeeVisaManagement.Tests;

public sealed class NewEmployeeWithExistingIdProposalApprovalTests
{
    private enum TestCommitOutcome
    {
        Success,
        CommitFailedBeforeCommit,
        CommitOutcomeAmbiguous
    }

    [Fact]
    public async Task Approving_valid_existing_id_proposal_creates_employee_with_sheet_id()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal);
        var employees = new TestEmployeeRepository([]);
        var sheets = new TestSheetsGateway(CreateSheetRows("HGL900"));
        var sender = new TestSender();
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            sheets,
            new TestSyncCheckLock(),
            sender);

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.Approved, proposal.Status);
        Assert.Equal("HGL900", proposal.EmployeeId);
        Assert.NotNull(proposal.EmployeeRecordId);
        Assert.Equal("HGL900", sender.CreatedEmployeeId);
        Assert.Empty(sheets.Writes);
        Assert.Contains(proposals.AuditLogs, audit => audit.Action == "Approved");
    }

    [Fact]
    public async Task Unmatched_employee_proposal_still_cannot_be_approved()
    {
        var proposal = CreateProposal("HGL900");
        proposal.Type = EmployeeSheetProposalType.UnmatchedEmployee;
        var proposals = new TestProposalRepository(proposal);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees: null!,
            sheets: null!,
            checkLock: new TestSyncCheckLock(),
            sender: null!);

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("not recognized", result.Errors[0], StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EmployeeSheetProposalStatus.PendingReview, proposal.Status);
        Assert.Empty(proposals.AuditLogs);
    }

    [Fact]
    public async Task Approving_existing_id_already_used_marks_proposal_needs_review()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal);
        var employees = new TestEmployeeRepository([
            new Employee
            {
                Id = Guid.NewGuid(),
                EmployeeId = "HGL900",
                FullName = "Existing Employee",
                PermitType = PermitType.EmploymentPermit
            }
        ]);
        var sheets = new TestSheetsGateway(CreateSheetRows("HGL900"));
        var sender = new TestSender();
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            sheets,
            new TestSyncCheckLock(),
            sender);

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
        Assert.False(sender.CreateWasSent);
        Assert.Empty(sheets.Writes);
    }

    [Fact]
    public async Task Archived_employee_with_same_employee_id_marks_proposal_needs_review()
    {
        var proposal = CreateProposal("HGL900");
        var archived = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = "HGL900",
            FullName = "Archived Employee",
            PermitType = PermitType.EmploymentPermit
        };
        archived.Archive("admin", DateTimeOffset.UtcNow);

        var proposals = new TestProposalRepository(proposal);
        var employees = new TestEmployeeRepository([archived]);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            new TestSender());

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
    }

    [Fact]
    public async Task Duplicate_employee_id_in_sheet_marks_proposal_needs_review()
    {
        var proposal = CreateProposal("HGL900");
        var duplicateRows = CreateSheetRows("HGL900").ToList();
        duplicateRows.Add(new GoogleSheetRow(
            3,
            [
                "HGL900", "Other Employee", "F", "Employment Permit", "2031-01-31",
                "Master", "Harvest Group", "Renew"
            ]));
        var proposals = new TestProposalRepository(proposal);
        var employees = new TestEmployeeRepository([]);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            new TestSheetsGateway(duplicateRows),
            new TestSyncCheckLock(),
            new TestSender());

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
    }

    [Fact]
    public async Task Employee_id_mismatch_marks_proposal_needs_review()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            new TestEmployeeRepository([]),
            new TestSheetsGateway(CreateSheetRows("HGL901")),
            new TestSyncCheckLock(),
            new TestSender());

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
    }

    [Fact]
    public async Task Existing_normalized_name_and_permit_type_marks_proposal_needs_review()
    {
        var proposal = CreateProposal("HGL900");
        var existing = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = "HGL899",
            FullName = "  SAMPLE   EMPLOYEE ",
            PermitType = PermitType.EmploymentPermit
        };
        var proposals = new TestProposalRepository(proposal);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            new TestEmployeeRepository([existing]),
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            new TestSender());

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
    }

    [Fact]
    public async Task Failed_create_command_marks_proposal_needs_review()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal);
        var sender = new TestSender(["Employee ID is already in use."]);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            new TestEmployeeRepository([]),
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            sender);

        var result = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
        Assert.Contains("Employee ID is already in use.", proposal.ReviewNote);
    }

    [Fact]
    public async Task Retry_after_creation_and_persistence_failure_does_not_auto_link_existing_employee()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal, failDecisionOnce: true);
        var employees = new TestEmployeeRepository([]);
        var sender = new TestSender();
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            sender);

        var first = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(first.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
        Assert.Contains("proposal persistence failed", proposal.ReviewNote);
        Assert.Null(proposal.EmployeeRecordId);
        Assert.Empty(proposals.AuditLogs);

        employees.Employees.Add(new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = "HGL900",
            FullName = "Sample Employee",
            PermitType = PermitType.EmploymentPermit
        });

        var retry = await handler.Handle(
            new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
            CancellationToken.None);

        Assert.False(retry.IsSuccess);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
        Assert.Null(proposal.EmployeeRecordId);
        Assert.Equal(1, sender.CreateCount);
    }

    [Fact]
    public async Task Persistent_recovery_save_failure_throws_and_does_not_persist_approval_audit()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(
            proposal,
            failDecisionOnce: true,
            failRecoverySave: true);
        var employees = new TestEmployeeRepository([]);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            employees,
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            new TestSender());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal("Simulated recovery persistence failure", exception.Message);
        Assert.Equal(EmployeeSheetProposalStatus.NeedsReview, proposal.Status);
        Assert.Null(proposal.EmployeeRecordId);
        Assert.Empty(proposals.AuditLogs);
        Assert.Equal(1, proposals.DecisionSaveCount);
        Assert.Equal(1, proposals.RecoverySaveCount);
    }

    [Fact]
    public async Task Transaction_creation_failure_does_not_enter_recovery()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal, failTransactionCreation: true);
        var handler = CreateHandler(proposal, proposals);

        await Assert.ThrowsAsync<EmployeeSheetProposalDecisionTransactionException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal(EmployeeSheetProposalStatus.PendingReview, proposal.Status);
        Assert.Null(proposal.EmployeeRecordId);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Empty(proposals.AuditLogs);
    }

    [Fact]
    public async Task Cancellation_after_confirmed_rollback_restores_proposal_without_recovery()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal, cancelDecisionAfterSaveFailure: true);
        var handler = CreateHandler(proposal, proposals);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal(EmployeeSheetProposalStatus.PendingReview, proposal.Status);
        Assert.Null(proposal.EmployeeRecordId);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Empty(proposals.AuditLogs);
    }

    [Fact]
    public async Task Rollback_failure_during_cancellation_preserves_both_exceptions()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(
            proposal,
            cancelDecisionAfterSaveFailure: true,
            failRollbackDuringCancellation: true);
        var handler = CreateHandler(proposal, proposals);

        var exception = await Assert.ThrowsAsync<AggregateException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Contains(exception.Flatten().InnerExceptions, inner => inner is OperationCanceledException);
        Assert.Contains(exception.Flatten().InnerExceptions, inner =>
            inner.Message == "Simulated rollback failure during cancellation");
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Empty(proposals.AuditLogs);
    }

    [Fact]
    public async Task Commit_failure_before_commit_does_not_attempt_recovery_save()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(
            proposal,
            commitOutcome: TestCommitOutcome.CommitFailedBeforeCommit);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            new TestEmployeeRepository([]),
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            new TestSender());

        await Assert.ThrowsAsync<EmployeeSheetProposalDecisionCommitException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal(1, proposals.DecisionSaveCount);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Empty(proposals.AuditLogs);
    }

    [Fact]
    public async Task Ambiguous_commit_outcome_does_not_attempt_recovery_save()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(
            proposal,
            commitOutcome: TestCommitOutcome.CommitOutcomeAmbiguous);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            new TestEmployeeRepository([]),
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            new TestSender());

        await Assert.ThrowsAsync<EmployeeSheetProposalDecisionCommitException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal(1, proposals.DecisionSaveCount);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Contains(proposals.AuditLogs, audit => audit.Action == "Approved");
        Assert.Equal(EmployeeSheetProposalStatus.Approved, proposal.Status);
    }

    [Fact]
    public async Task Disposal_failure_after_successful_commit_does_not_trigger_recovery()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(proposal, failDisposeAfterCommit: true);
        var handler = CreateHandler(proposal, proposals);

        await Assert.ThrowsAsync<EmployeeSheetProposalDecisionDisposalException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal(EmployeeSheetProposalStatus.Approved, proposal.Status);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Contains(proposals.AuditLogs, audit => audit.Action == "Approved");
    }

    [Fact]
    public async Task Disposal_failure_after_rollback_does_not_trigger_recovery()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(
            proposal,
            failDecisionOnce: true,
            failDisposeAfterRollback: true);
        var handler = CreateHandler(proposal, proposals);

        var exception = await Assert.ThrowsAsync<AggregateException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Contains(exception.Flatten().InnerExceptions, inner =>
            inner is InvalidOperationException &&
            inner.Message == "Simulated transactional persistence failure");
        Assert.Contains(exception.Flatten().InnerExceptions, inner =>
            inner.Message == "Simulated transaction disposal failure");
        Assert.Equal(EmployeeSheetProposalStatus.PendingReview, proposal.Status);
        Assert.Null(proposal.EmployeeRecordId);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Empty(proposals.AuditLogs);
    }

    private static ReviewEmployeeSheetProposalHandler CreateHandler(
        EmployeeSheetProposal proposal,
        TestProposalRepository proposals) =>
        new(
            proposals,
            new TestEmployeeRepository([]),
            new TestSheetsGateway(CreateSheetRows(proposal.EmployeeId!)),
            new TestSyncCheckLock(),
            new TestSender());

    [Fact]
    public async Task Rollback_failure_does_not_attempt_recovery_save()
    {
        var proposal = CreateProposal("HGL900");
        var proposals = new TestProposalRepository(
            proposal,
            failRollback: true);
        var handler = new ReviewEmployeeSheetProposalHandler(
            proposals,
            new TestEmployeeRepository([]),
            new TestSheetsGateway(CreateSheetRows("HGL900")),
            new TestSyncCheckLock(),
            new TestSender());

        await Assert.ThrowsAsync<AggregateException>(() =>
            handler.Handle(
                new ReviewEmployeeSheetProposalCommand(proposal.Id, true, null, "reviewer"),
                CancellationToken.None));

        Assert.Equal(1, proposals.DecisionSaveCount);
        Assert.Equal(0, proposals.RecoverySaveCount);
        Assert.Empty(proposals.AuditLogs);
    }

    private static EmployeeSheetProposal CreateProposal(string employeeId)
    {
        var sheetValues = JsonSerializer.Serialize(new
        {
            EmployeeId = employeeId,
            FullName = "Sample Employee",
            Sex = Sex.Male,
            PermitType = PermitType.EmploymentPermit,
            PermitExpiryDate = (DateOnly?)new DateOnly(2030, 1, 31),
            Subsidiary = Subsidiary.HarvestGroup,
            Qualifications = "Bachelor",
            RenewalDecision = RenewalDecision.Renew
        });
        return new EmployeeSheetProposal
        {
            Id = Guid.NewGuid(),
            Type = EmployeeSheetProposalType.NewEmployeeWithExistingId,
            Status = EmployeeSheetProposalStatus.PendingReview,
            ProposalKey = $"NewEmployeeWithExistingId|{employeeId}",
            EmployeeId = employeeId,
            SheetRowNumber = 2,
            ProposedValuesJson = sheetValues,
            ProposedFingerprint = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(sheetValues))),
            SnapshotHash = "snapshot",
            DetectedAt = DateTimeOffset.UtcNow,
            LastDetectedAt = DateTimeOffset.UtcNow
        };
    }

    private static IReadOnlyList<GoogleSheetRow> CreateSheetRows(string employeeId) =>
    [
        new(1,
        [
            "EmployeeID", "Name", "Sex", "Permit Type", "Date of Expiry",
            "Educational Qualification", "Applied Under Business Subsidiary", "Decision to Renew"
        ]),
        new(2,
        [
            employeeId, "Sample Employee", "M", "Employment Permit", "2030-01-31",
            "Bachelor", "Harvest Group", "Renew"
        ])
    ];

    private sealed class TestProposalRepository(
        EmployeeSheetProposal proposal,
        bool failDecisionOnce = false,
        bool failRecoverySave = false,
        bool failRollback = false,
        TestCommitOutcome commitOutcome = TestCommitOutcome.Success,
        bool failTransactionCreation = false,
        bool cancelDecisionAfterSaveFailure = false,
        bool failRollbackDuringCancellation = false,
        bool failDisposeAfterCommit = false,
        bool failDisposeAfterRollback = false)
        : IEmployeeSheetProposalRepository
    {
        private bool failDecisionOnce = failDecisionOnce;

        public List<AuditLog> AuditLogs { get; } = [];
        public int DecisionSaveCount { get; private set; }
        public int RecoverySaveCount { get; private set; }
        public Task<List<EmployeeSheetProposal>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new List<EmployeeSheetProposal> { proposal });

        public Task<EmployeeSheetProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(id == proposal.Id ? proposal : null);

        public Task AddAsync(EmployeeSheetProposal item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            RecoverySaveCount++;
            if (failRecoverySave)
            {
                throw new InvalidOperationException("Simulated recovery persistence failure");
            }

            return Task.CompletedTask;
        }

        public Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
            RecordAuditAsync(auditLog);

        public Task SaveDecisionWithAuditAsync(
            EmployeeSheetProposal proposal,
            AuditLog auditLog,
            CancellationToken cancellationToken)
        {
            DecisionSaveCount++;
            if (failTransactionCreation)
            {
                RestoreProposalAfterUncommittedFailure(proposal);
                throw new EmployeeSheetProposalDecisionTransactionException(
                    new InvalidOperationException("Simulated transaction creation failure"));
            }

            if (cancelDecisionAfterSaveFailure)
            {
                if (failRollbackDuringCancellation)
                {
                    throw new AggregateException(
                        "Proposal decision cancellation occurred and transaction rollback could not be confirmed.",
                        new OperationCanceledException("Simulated save cancellation"),
                        new InvalidOperationException("Simulated rollback failure during cancellation"));
                }

                RestoreProposalAfterUncommittedFailure(proposal);
                throw new OperationCanceledException("Simulated save cancellation");
            }

            if (failRollback)
            {
                throw new AggregateException(
                    "Proposal decision persistence failed and transaction rollback could not be confirmed.",
                    new InvalidOperationException("Simulated SaveChanges failure"),
                    new InvalidOperationException("Simulated rollback failure"));
            }

            if (failDecisionOnce)
            {
                failDecisionOnce = false;
                if (failDisposeAfterRollback)
                {
                    RestoreProposalAfterUncommittedFailure(proposal);
                    throw new AggregateException(
                        "Decision save failed after confirmed rollback, but transaction disposal also failed; recovery was not attempted.",
                        new InvalidOperationException("Simulated transactional persistence failure"),
                        new InvalidOperationException("Simulated transaction disposal failure"));
                }

                throw new EmployeeSheetProposalDecisionPersistenceException(
                    new InvalidOperationException("Simulated transactional persistence failure"));
            }

            if (commitOutcome != TestCommitOutcome.Success)
            {
                if (commitOutcome == TestCommitOutcome.CommitFailedBeforeCommit)
                    RestoreProposalAfterUncommittedFailure(proposal);
                else
                    AuditLogs.Add(auditLog);

                throw new EmployeeSheetProposalDecisionCommitException(
                    new InvalidOperationException(
                        commitOutcome == TestCommitOutcome.CommitFailedBeforeCommit
                            ? "Simulated commit failure before commit"
                            : "Simulated ambiguous commit outcome"));
            }

            AuditLogs.Add(auditLog);
            if (failDisposeAfterCommit)
                throw new EmployeeSheetProposalDecisionDisposalException(
                    new InvalidOperationException("Simulated transaction disposal failure"));

            return Task.CompletedTask;
        }

        private static void RestoreProposalAfterUncommittedFailure(EmployeeSheetProposal proposal)
        {
            proposal.Status = EmployeeSheetProposalStatus.PendingReview;
            proposal.EmployeeRecordId = null;
        }

        private Task RecordAuditAsync(AuditLog auditLog)
        {
            AuditLogs.Add(auditLog);
            return Task.CompletedTask;
        }

    }

    private sealed class TestEmployeeRepository(List<Employee> employees) : IEmployeeRepository
    {
        public List<Employee> Employees => employees;

        public Task<Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Employee?>(employees.FirstOrDefault(employee => employee.Id == id));

        public Task<Employee?> GetByIdIncludingArchivedAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Employee?>(employees.FirstOrDefault(employee => employee.Id == id));

        public Task<Employee> AddAsync(Employee item, CancellationToken cancellationToken) =>
            Task.FromResult(item);

        public Task<Employee> AddWithAuditAsync(Employee item, AuditLog auditLog, CancellationToken cancellationToken)
        {
            employees.Add(item);
            return Task.FromResult(item);
        }

        public Task<List<Employee>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(employees.Where(employee => employee.ArchivedAt is null).ToList());

        public Task<List<Employee>> GetAllIncludingArchivedAsync(CancellationToken cancellationToken) =>
            Task.FromResult(employees.ToList());

        public Task UpdateAsync(Employee item, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task UpdateWithAuditAsync(Employee item, AuditLog auditLog, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<(List<Employee> Employees, int TotalCount)> GetPagedAsync(
            int pageNumber,
            int pageSize,
            string? searchTerm,
            PermitStatus? permitStatus,
            PermitExpiryRange? expiryRange,
            DateOnly today,
            CancellationToken cancellationToken) =>
            Task.FromResult((employees, employees.Count));

        public Task<(List<ArchivedEmployeeDto> Employees, int TotalCount)> GetArchivedPagedAsync(
            int pageNumber,
            int pageSize,
            string? searchTerm,
            DateOnly today,
            CancellationToken cancellationToken) =>
            Task.FromResult((new List<ArchivedEmployeeDto>(), 0));

        public Task<EmployeeDashboardSummaryDto> GetDashboardSummaryAsync(
            DateOnly today,
            CancellationToken cancellationToken) =>
            Task.FromResult(new EmployeeDashboardSummaryDto(0, 0, 0, 0, 0, 0));
    }

    private sealed class TestSheetsGateway(IReadOnlyList<GoogleSheetRow> rows)
        : IGoogleSheetsGateway
    {
        public List<GoogleSheetEmployeeIdWrite> Writes { get; } = [];

        public Task<IReadOnlyList<GoogleSheetRow>> ReadRowsAsync(CancellationToken cancellationToken) =>
            Task.FromResult(rows);

        public Task WriteEmployeeIdsAsync(
            IReadOnlyCollection<GoogleSheetEmployeeIdWrite> updates,
            CancellationToken cancellationToken)
        {
            Writes.AddRange(updates);
            return Task.CompletedTask;
        }
    }

    private sealed class TestSender : ISender
    {
        private readonly IReadOnlyCollection<string>? errors;

        public TestSender(IReadOnlyCollection<string>? errors = null)
        {
            this.errors = errors;
        }

        public bool CreateWasSent { get; private set; }
        public int CreateCount { get; private set; }
        public string? CreatedEmployeeId { get; private set; }

        public Task<TResponse> Send<TResponse>(
            IRequest<TResponse> request,
            CancellationToken cancellationToken = default)
        {
            if (request is CreateEmployeeCommand command)
            {
                CreateWasSent = true;
                CreateCount++;
                CreatedEmployeeId = command.EmployeeId;
                if (errors is not null)
                {
                    var failedResponse = Result<EmployeeDto>.Fail(errors.ToList());
                    return Task.FromResult((TResponse)(object)failedResponse);
                }

                var response = Result<EmployeeDto>.Success(new EmployeeDto
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = command.EmployeeId!,
                    FullName = command.FullName,
                    Sex = command.Sex,
                    PermitType = command.PermitType,
                    PermitExpiryDate = command.PermitExpiryDate,
                    Subsidiary = command.Subsidiary,
                    RenewalDecision = command.RenewalDecision
                });
                return Task.FromResult((TResponse)(object)response);
            }

            throw new NotSupportedException();
        }

        public Task<object?> Send(
            object request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task Send<TRequest>(
            TRequest request,
            CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
            IStreamRequest<TResponse> request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(
            object request,
            CancellationToken cancellationToken = default) =>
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
