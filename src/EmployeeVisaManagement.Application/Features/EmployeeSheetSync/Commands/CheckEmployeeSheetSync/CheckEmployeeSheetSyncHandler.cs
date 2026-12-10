using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.PreviewEmployeeSheetSync;
namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.CheckEmployeeSheetSync;

public sealed class CheckEmployeeSheetSyncHandler(
    PreviewEmployeeSheetSyncHandler comparer,
    IEmployeeSheetProposalRepository proposals,
    IEmployeeSheetSyncRunRepository syncRuns,
    INotificationService notifications,
    ILogger<CheckEmployeeSheetSyncHandler> logger,
    IEmployeeSheetSyncCheckLock checkLock)
    : IRequestHandler<CheckEmployeeSheetSyncCommand, Result<EmployeeSheetSyncPreviewDto>>
{
    public async Task<Result<EmployeeSheetSyncPreviewDto>> Handle(
        CheckEmployeeSheetSyncCommand request,
        CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        await using var checkLease = await checkLock.AcquireAsync(cancellationToken);
        var run = new EmployeeSheetSyncRun
        {
            Id = Guid.NewGuid(),
            Trigger = request.Trigger,
            Status = EmployeeSheetSyncRunStatus.Running,
            TriggeredByUserId = request.TriggeredByUserId,
            StartedAt = DateTimeOffset.UtcNow
        };
        await syncRuns.AddAndSaveAsync(run, cancellationToken);

        try
        {
        await using var transaction = await syncRuns.BeginTransactionAsync(cancellationToken);
        var comparison = await comparer.CompareAsync(cancellationToken);
        var allProposals = await proposals.GetAllAsync(cancellationToken);
        var open = allProposals.Where(proposal => IsOpen(proposal.Status))
            .ToDictionary(proposal => proposal.ProposalKey, StringComparer.Ordinal);
        var observedKeys = new HashSet<string>(StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;
        var createdCount = 0;
        var flaggedCount = 0;

        var employeesById = comparison.Employees.ToDictionary(
            employee => employee.EmployeeId,
            StringComparer.OrdinalIgnoreCase);
        var syncRows = comparison.Preview.Rows.ToDictionary(row => row.RowNumber);
        foreach (var parsed in comparison.ParsedSheet.Rows.Values)
        {
            var syncRow = syncRows[parsed.RowNumber];
            var employee = !string.IsNullOrWhiteSpace(parsed.EmployeeId) &&
                employeesById.TryGetValue(parsed.EmployeeId, out var matched)
                ? matched
                : null;

            if (syncRow.Status is EmployeeSheetSyncRowStatus.Invalid or EmployeeSheetSyncRowStatus.DuplicateInSheet)
            {
                var invalidKey = employee is not null
                    ? $"ModifiedEmployee|{employee.EmployeeId}"
                    : !string.IsNullOrWhiteSpace(parsed.EmployeeId)
                        ? $"NewEmployeeWithExistingId|{parsed.EmployeeId}"
                        : $"NewEmployeeCandidate|{EmployeeSheetRowMapper.NormalizeIdentityName(parsed.FullName)}|{parsed.PermitType}";
                if (open.TryGetValue(invalidKey, out var invalidProposal))
                {
                    observedKeys.Add(invalidKey);
                    invalidProposal.Status = EmployeeSheetProposalStatus.NeedsReview;
                    invalidProposal.LastDetectedAt = now;
                    invalidProposal.ReviewNote = "The source row is now invalid or duplicated. Review it before approving.";
                    flaggedCount++;
                }
                continue;
            }

            EmployeeSheetProposalType? type = syncRow.Status switch
            {
                EmployeeSheetSyncRowStatus.Modified => EmployeeSheetProposalType.ModifiedEmployee,
                EmployeeSheetSyncRowStatus.Unmatched when string.IsNullOrWhiteSpace(parsed.EmployeeId)
                    => EmployeeSheetProposalType.NewEmployeeCandidate,
                EmployeeSheetSyncRowStatus.Unmatched => EmployeeSheetProposalType.NewEmployeeWithExistingId,
                _ => null
            };
            if (type is null)
                continue;

            var key = MakeRowKey(type.Value, parsed, employee);
            observedKeys.Add(key);
            var databaseValues = employee is null ? null : EmployeeSheetProposalSnapshot.DatabaseValues(employee);
            var proposedValues = EmployeeSheetProposalSnapshot.SheetValues(parsed);
            var databaseFingerprint = databaseValues is null
                ? null
                : EmployeeSheetProposalSnapshot.Fingerprint(databaseValues);
            var proposedFingerprint = EmployeeSheetProposalSnapshot.Fingerprint(proposedValues);
            var proposal = open.GetValueOrDefault(key);

            if (proposal is null)
            {
                var prior = allProposals.FirstOrDefault(item =>
                    item.ProposalKey == key &&
                    item.Status == EmployeeSheetProposalStatus.Rejected &&
                    item.ProposedFingerprint == proposedFingerprint);
                if (prior is not null)
                    continue;

                proposal = new EmployeeSheetProposal
                {
                    Id = Guid.NewGuid(),
                    Type = type.Value,
                    Status = EmployeeSheetProposalStatus.PendingReview,
                    ProposalKey = key,
                    EmployeeId = employee?.EmployeeId ?? parsed.EmployeeId,
                    EmployeeRecordId = employee?.Id,
                    SheetRowNumber = parsed.RowNumber,
                    DatabaseValuesJson = databaseValues,
                    ProposedValuesJson = proposedValues,
                    DatabaseFingerprint = databaseFingerprint,
                    ProposedFingerprint = proposedFingerprint,
                    SnapshotHash = comparison.Preview.SnapshotHash,
                    DetectedAt = now,
                    LastDetectedAt = now
                };
                await proposals.AddAsync(proposal, cancellationToken);
                open.Add(key, proposal);
                createdCount++;
                continue;
            }

            proposal.SheetRowNumber = parsed.RowNumber;
            proposal.LastDetectedAt = now;
            proposal.SnapshotHash = comparison.Preview.SnapshotHash;
            UpdateOpenProposal(proposal, databaseValues, databaseFingerprint, proposedValues, proposedFingerprint,
                comparison.Preview.SnapshotHash, now, ref flaggedCount);
        }

        foreach (var employee in comparison.Employees)
        {
            if (comparison.Preview.Rows.Any(row =>
                string.Equals(row.EmployeeId, employee.EmployeeId, StringComparison.OrdinalIgnoreCase)))
                continue;

            var key = $"MissingEmployee|{employee.EmployeeId}";
            observedKeys.Add(key);
            var databaseValues = EmployeeSheetProposalSnapshot.DatabaseValues(employee);
            var fingerprint = EmployeeSheetProposalSnapshot.Fingerprint(databaseValues);
            var proposal = open.GetValueOrDefault(key);
            if (proposal is null)
            {
                var prior = allProposals.FirstOrDefault(item =>
                    item.ProposalKey == key &&
                    (item.Status == EmployeeSheetProposalStatus.Rejected ||
                     item.Status == EmployeeSheetProposalStatus.Approved) &&
                    item.DatabaseFingerprint == fingerprint);
                if (prior is not null)
                    continue;
                proposal = new EmployeeSheetProposal
                {
                    Id = Guid.NewGuid(),
                    Type = EmployeeSheetProposalType.MissingEmployee,
                    Status = EmployeeSheetProposalStatus.PendingReview,
                    ProposalKey = key,
                    EmployeeId = employee.EmployeeId,
                    EmployeeRecordId = employee.Id,
                    DatabaseValuesJson = databaseValues,
                    DatabaseFingerprint = fingerprint,
                    ProposedValuesJson = "null",
                    ProposedFingerprint = EmployeeSheetProposalSnapshot.Fingerprint("null"),
                    SnapshotHash = comparison.Preview.SnapshotHash,
                    DetectedAt = now,
                    LastDetectedAt = now
                };
                await proposals.AddAsync(proposal, cancellationToken);
                open.Add(key, proposal);
                createdCount++;
            }
            else
            {
                proposal.LastDetectedAt = now;
                var expectedDatabaseFingerprint = proposal.Status == EmployeeSheetProposalStatus.NeedsReview
                    ? proposal.LatestDatabaseFingerprint ?? proposal.DatabaseFingerprint
                    : proposal.DatabaseFingerprint;
                if (expectedDatabaseFingerprint != fingerprint)
                {
                    if (proposal.DatabaseFingerprint == fingerprint)
                    {
                        proposal.Status = EmployeeSheetProposalStatus.PendingReview;
                        proposal.LatestDatabaseValuesJson = null;
                        proposal.LatestDatabaseFingerprint = null;
                        proposal.LatestSnapshotHash = null;
                        proposal.ReviewNote = null;
                    }
                    else
                    {
                        proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
                        proposal.LatestDatabaseValuesJson = databaseValues;
                        proposal.LatestDatabaseFingerprint = fingerprint;
                        proposal.LatestSnapshotHash = comparison.Preview.SnapshotHash;
                        proposal.ReviewNote = "Employee data changed in the application while this missing-employee proposal was pending.";
                        flaggedCount++;
                    }
                }
            }
        }

        foreach (var stale in open.Values.Where(proposal => !observedKeys.Contains(proposal.ProposalKey)))
        {
            stale.Status = EmployeeSheetProposalStatus.NoLongerApplicable;
            stale.LastDetectedAt = now;
        }

        await proposals.SaveChangesAsync(cancellationToken);
        comparison.Preview.CreatedProposalCount = createdCount;
        comparison.Preview.FlaggedForReviewCount = flaggedCount;
        run.Status = EmployeeSheetSyncRunStatus.Completed;
        run.CompletedAt = DateTimeOffset.UtcNow;
        run.SnapshotHash = comparison.Preview.SnapshotHash;
        run.DataRowCount = comparison.Preview.DataRowCount;
        run.ModifiedCount = comparison.Preview.ModifiedCount;
        run.UnchangedCount = comparison.Preview.UnchangedCount;
        run.UnmatchedCount = comparison.Preview.UnmatchedCount;
        run.MissingCount = comparison.Preview.MissingEmployees.Count;
        run.InvalidCount = comparison.Preview.InvalidCount;
        run.DuplicateCount = comparison.Preview.DuplicateCount;
        run.CreatedProposalCount = createdCount;
        run.FlaggedProposalCount = flaggedCount;
        await syncRuns.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (createdCount > 0)
        {
            try
            {
                await notifications.NotifyAdminHrOfPendingSheetProposalsAsync(
                    createdCount,
                    CancellationToken.None);
            }
            catch (Exception notificationException)
            {
                logger.LogError(
                    notificationException,
                    "{EventName} failed after sync run {SyncRunId} committed",
                    "Notification.PendingSheetProposals.Failed",
                    run.Id);
            }
        }
        return Result<EmployeeSheetSyncPreviewDto>.Success(comparison.Preview);
        }
        catch (Exception exception)
        {
            run.Status = EmployeeSheetSyncRunStatus.Failed;
            run.CompletedAt = DateTimeOffset.UtcNow;
            run.FailureMessage = exception.Message.Length > 2000
                ? exception.Message[..2000]
                : exception.Message;
            await syncRuns.RecordFailureAsync(run, CancellationToken.None);
            logger.LogError(
                "{EventName} failed for {SyncRunId} with {Trigger} after {DurationMs:0.000} ms; {ExceptionType}; stack trace: {StackTrace}",
                "Integration.GoogleSheetsSync.Failed", run.Id, run.Trigger,
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                exception.GetType().FullName, exception.StackTrace);
            try
            {
                await notifications.NotifySyncFailureAsync(run.Id, run.FailureMessage, CancellationToken.None);
            }
            catch (Exception notificationException)
            {
                logger.LogError(
                    "{EventName} failed for {SyncRunId} with {ExceptionType}; stack trace: {StackTrace}",
                    "Notification.SyncFailure.Create.Failed", run.Id,
                    notificationException.GetType().FullName, notificationException.StackTrace);
            }
            if (exception is OperationCanceledException)
                throw;
            return Result<EmployeeSheetSyncPreviewDto>.Fail($"Google Sheets check failed: {exception.Message}");
        }
    }

    private static void UpdateOpenProposal(
        EmployeeSheetProposal proposal,
        string? databaseValues,
        string? databaseFingerprint,
        string proposedValues,
        string proposedFingerprint,
        string snapshotHash,
        DateTimeOffset now,
        ref int flaggedCount)
    {
        var currentExpectedFingerprint = proposal.Status == EmployeeSheetProposalStatus.NeedsReview
            ? proposal.LatestProposedFingerprint ?? proposal.ProposedFingerprint
            : proposal.ProposedFingerprint;
        var currentDatabaseFingerprint = proposal.Status == EmployeeSheetProposalStatus.NeedsReview
            ? proposal.LatestDatabaseFingerprint ?? proposal.DatabaseFingerprint
            : proposal.DatabaseFingerprint;

        if (currentExpectedFingerprint == proposedFingerprint &&
            currentDatabaseFingerprint == databaseFingerprint)
            return;

        if (proposal.ProposedFingerprint == proposedFingerprint &&
            proposal.DatabaseFingerprint == databaseFingerprint)
        {
            proposal.Status = EmployeeSheetProposalStatus.PendingReview;
            proposal.LatestDatabaseValuesJson = null;
            proposal.LatestProposedValuesJson = null;
            proposal.LatestDatabaseFingerprint = null;
            proposal.LatestProposedFingerprint = null;
            proposal.LatestSnapshotHash = null;
            proposal.ReviewNote = null;
            return;
        }

        proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
        proposal.LatestDatabaseValuesJson = databaseValues;
        proposal.LatestProposedValuesJson = proposedValues;
        proposal.LatestDatabaseFingerprint = databaseFingerprint;
        proposal.LatestProposedFingerprint = proposedFingerprint;
        proposal.LatestSnapshotHash = snapshotHash;
        proposal.ReviewNote = "The Google Sheets row or database record changed while this proposal was pending. Review the latest values before approving.";
        flaggedCount++;
    }

    private static bool IsOpen(EmployeeSheetProposalStatus status) =>
        status is EmployeeSheetProposalStatus.PendingReview or EmployeeSheetProposalStatus.NeedsReview;

    private static string MakeRowKey(
        EmployeeSheetProposalType type,
        ParsedEmployeeSheetRow row,
        EmployeeVisaManagement.Domain.Entities.Employee? employee) => type switch
    {
        EmployeeSheetProposalType.ModifiedEmployee => $"ModifiedEmployee|{employee!.EmployeeId}",
        EmployeeSheetProposalType.UnmatchedEmployee => $"UnmatchedEmployee|{row.EmployeeId}",
        EmployeeSheetProposalType.NewEmployeeWithExistingId => $"NewEmployeeWithExistingId|{row.EmployeeId}",
        _ => $"NewEmployeeCandidate|{EmployeeSheetRowMapper.NormalizeIdentityName(row.FullName)}|{row.PermitType}"
    };
}
