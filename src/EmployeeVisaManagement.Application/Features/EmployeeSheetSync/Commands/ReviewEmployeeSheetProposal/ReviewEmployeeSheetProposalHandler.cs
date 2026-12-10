using System.Text.Json;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateEmployeeRecord;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Application.Exceptions;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposal;

public sealed class ReviewEmployeeSheetProposalHandler(
    IEmployeeSheetProposalRepository proposals,
    IEmployeeRepository employees,
    IGoogleSheetsGateway sheets,
    IEmployeeSheetSyncCheckLock checkLock,
    ISender sender)
    : IRequestHandler<ReviewEmployeeSheetProposalCommand, Result<EmployeeSheetProposalDto>>
{
    public async Task<Result<EmployeeSheetProposalDto>> Handle(
        ReviewEmployeeSheetProposalCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ReviewedByUserId))
            return Result<EmployeeSheetProposalDto>.Fail("The authenticated user could not be determined.");
        if (request.ReviewNote?.Length > 1000)
            return Result<EmployeeSheetProposalDto>.Fail("Review note cannot exceed 1000 characters.");

        await using var checkLease = await checkLock.AcquireAsync(cancellationToken);
        var proposal = await proposals.GetByIdAsync(request.ProposalId, cancellationToken);
        if (proposal is null)
            return Result<EmployeeSheetProposalDto>.Fail("Proposal not found.");
        if (proposal.Status is not (EmployeeSheetProposalStatus.PendingReview or EmployeeSheetProposalStatus.NeedsReview))
            return Result<EmployeeSheetProposalDto>.Fail("Only proposals awaiting review can be approved or rejected.");

        if (!request.Approve)
        {
            proposal.Status = EmployeeSheetProposalStatus.Rejected;
            proposal.ReviewedByUserId = request.ReviewedByUserId;
            proposal.ReviewedAt = DateTimeOffset.UtcNow;
            proposal.ReviewNote = request.ReviewNote;
            await AddDecisionAuditAsync(proposal, request, cancellationToken);
            await proposals.SaveChangesAsync(cancellationToken);
            return Result<EmployeeSheetProposalDto>.Success(EmployeeSheetProposalSnapshot.ToDto(proposal));
        }

        if (proposal.Type == EmployeeSheetProposalType.UnmatchedEmployee)
            return Result<EmployeeSheetProposalDto>.Fail("This employee ID is not recognized. Resolve the employee identity before approving this proposal.");

        if (proposal.Type == EmployeeSheetProposalType.MissingEmployee)
        {
            if (!proposal.EmployeeRecordId.HasValue)
                return Result<EmployeeSheetProposalDto>.Fail("The missing employee proposal has no linked employee record.");

            var missingEmployee = await employees.GetByIdAsync(proposal.EmployeeRecordId.Value, cancellationToken);
            if (missingEmployee is null)
                return Result<EmployeeSheetProposalDto>.Fail("The employee record no longer exists or is already archived.");

            var archivedAt = DateTimeOffset.UtcNow;
            var databaseValues = EmployeeSheetProposalSnapshot.DatabaseValues(missingEmployee);
            missingEmployee.Archive(request.ReviewedByUserId, archivedAt);
            await proposals.AddAuditLogAsync(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = "Employee",
                EntityId = missingEmployee.EmployeeId,
                Action = "Archived",
                PerformedByUserId = request.ReviewedByUserId,
                PerformedAt = archivedAt,
                Changes = JsonSerializer.Serialize(new
                {
                    before = JsonSerializer.Deserialize<JsonElement>(databaseValues),
                    after = new
                    {
                        missingEmployee.EmployeeId,
                        missingEmployee.FullName,
                        missingEmployee.Sex,
                        missingEmployee.PermitType,
                        missingEmployee.PermitExpiryDate,
                        missingEmployee.Subsidiary,
                        missingEmployee.Qualifications,
                        missingEmployee.RenewalDecision,
                        missingEmployee.ArchivedAt,
                        missingEmployee.ArchivedByUserId
                    }
                })
            }, cancellationToken);

            proposal.Status = EmployeeSheetProposalStatus.Approved;
            proposal.ReviewedByUserId = request.ReviewedByUserId;
            proposal.ReviewedAt = DateTimeOffset.UtcNow;
            proposal.ReviewNote = request.ReviewNote;
            await AddDecisionAuditAsync(proposal, request, cancellationToken);
            await proposals.SaveChangesAsync(cancellationToken);
            return Result<EmployeeSheetProposalDto>.Success(EmployeeSheetProposalSnapshot.ToDto(proposal));
        }

        var sheetRows = await sheets.ReadRowsAsync(cancellationToken);
        var parsedSheet = EmployeeSheetImportAnalyzer.ParseRows(sheetRows);
        ParsedEmployeeSheetRow? parsedRow = proposal.Type == EmployeeSheetProposalType.ModifiedEmployee
            ? parsedSheet.Rows.Values.FirstOrDefault(row =>
                string.Equals(row.EmployeeId, proposal.EmployeeId, StringComparison.OrdinalIgnoreCase))
            : proposal.Type == EmployeeSheetProposalType.NewEmployeeWithExistingId
                ? proposal.SheetRowNumber.HasValue
                    ? parsedSheet.Rows.GetValueOrDefault(proposal.SheetRowNumber.Value)
                    : null
            : parsedSheet.Rows.GetValueOrDefault(proposal.SheetRowNumber ?? -1);

        if (parsedRow is null || parsedRow.Errors.Count > 0)
            return await MarkNeedsReviewAsync(proposal, request,
                "The source row is missing or invalid. Refresh the check and review it again.",
                cancellationToken);

        var sheetValues = EmployeeSheetProposalSnapshot.SheetValues(parsedRow);
        var sheetFingerprint = EmployeeSheetProposalSnapshot.Fingerprint(sheetValues);
        var expectedSheetFingerprint = proposal.Status == EmployeeSheetProposalStatus.NeedsReview
            ? proposal.LatestProposedFingerprint ?? proposal.ProposedFingerprint
            : proposal.ProposedFingerprint;
        if (sheetFingerprint != expectedSheetFingerprint)
        {
            proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
            proposal.LatestProposedValuesJson = sheetValues;
            proposal.LatestProposedFingerprint = sheetFingerprint;
            proposal.LatestSnapshotHash = await GetCurrentSnapshotHashAsync(sheetRows, cancellationToken);
            proposal.LastDetectedAt = DateTimeOffset.UtcNow;
            proposal.ReviewNote = "The sheet row changed after the last check. Review the latest values before approving.";
            await proposals.SaveChangesAsync(cancellationToken);
            return Result<EmployeeSheetProposalDto>.Fail("The sheet row changed after the last check. Review the latest values before approving.");
        }

        Employee? employee = null;
        if (proposal.Type == EmployeeSheetProposalType.ModifiedEmployee)
        {
            employee = proposal.EmployeeRecordId.HasValue
                ? await employees.GetByIdAsync(proposal.EmployeeRecordId.Value, cancellationToken)
                : null;
            if (employee is null)
                return await MarkNeedsReviewAsync(proposal, request,
                    "The employee record no longer exists. Refresh the check and review it again.", cancellationToken);

            var currentDatabaseValues = EmployeeSheetProposalSnapshot.DatabaseValues(employee);
            var currentDatabaseFingerprint = EmployeeSheetProposalSnapshot.Fingerprint(currentDatabaseValues);
            var expectedDatabaseFingerprint = proposal.Status == EmployeeSheetProposalStatus.NeedsReview
                ? proposal.LatestDatabaseFingerprint ?? proposal.DatabaseFingerprint
                : proposal.DatabaseFingerprint;
            if (currentDatabaseFingerprint != expectedDatabaseFingerprint)
            {
                proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
                proposal.LatestDatabaseValuesJson = currentDatabaseValues;
                proposal.LatestDatabaseFingerprint = currentDatabaseFingerprint;
                proposal.LastDetectedAt = DateTimeOffset.UtcNow;
                proposal.ReviewNote = "The employee record changed in the application after the last check. Review the latest values before approving.";
                await proposals.SaveChangesAsync(cancellationToken);
                return Result<EmployeeSheetProposalDto>.Fail("The employee record changed after the last check. Review the latest values before approving.");
            }
        }

        if (proposal.Type == EmployeeSheetProposalType.NewEmployeeCandidate)
        {
            if (!string.IsNullOrWhiteSpace(parsedRow.EmployeeId))
                return await MarkNeedsReviewAsync(proposal, request,
                    "The row now contains an EmployeeID. Refresh the check before approving.", cancellationToken);

            if (proposal.EmployeeRecordId.HasValue && !string.IsNullOrWhiteSpace(proposal.EmployeeId))
            {
                await sheets.WriteEmployeeIdsAsync(
                    [new(parsedRow.RowNumber, parsedSheet.Header.EmployeeId + 1, proposal.EmployeeId)],
                    cancellationToken);
            }
            else
            {
                var sameIdentity = await employees.GetAllAsync(cancellationToken);
                if (sameIdentity.Any(existing =>
                    EmployeeSheetRowMapper.NormalizeIdentityName(existing.FullName) ==
                    EmployeeSheetRowMapper.NormalizeIdentityName(parsedRow.FullName) &&
                    existing.PermitType == parsedRow.PermitType))
                    return await MarkNeedsReviewAsync(proposal, request,
                        "An employee with this name and permit type already exists. Resolve the identity before creating another record.",
                        cancellationToken);

                var created = await sender.Send(new CreateEmployeeCommand(
                    parsedRow.FullName,
                    parsedRow.Sex!.Value,
                    parsedRow.PermitType!.Value,
                    parsedRow.PermitExpiryDate,
                    parsedRow.Subsidiary!.Value,
                    parsedRow.Qualifications,
                    parsedRow.RenewalDecision,
                    request.ReviewedByUserId), cancellationToken);
                if (!created.IsSuccess || created.Value is null)
                    return Result<EmployeeSheetProposalDto>.Fail(created.Errors);

                proposal.EmployeeId = created.Value.EmployeeId;
                proposal.EmployeeRecordId = created.Value.Id;
                try
                {
                    await sheets.WriteEmployeeIdsAsync(
                        [new(parsedRow.RowNumber, parsedSheet.Header.EmployeeId + 1, created.Value.EmployeeId)],
                        cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
                    proposal.ReviewNote = $"Employee {created.Value.EmployeeId} was created, but writing the ID back failed. Retry approval to retry the ID write-back. {exception.Message}";
                    proposal.LatestProposedValuesJson = sheetValues;
                    proposal.LatestProposedFingerprint = sheetFingerprint;
                    proposal.LatestSnapshotHash = proposal.SnapshotHash;
                    await proposals.SaveChangesAsync(cancellationToken);
                    return Result<EmployeeSheetProposalDto>.Fail(proposal.ReviewNote);
                }
            }
        }
        else if (proposal.Type == EmployeeSheetProposalType.NewEmployeeWithExistingId)
        {
            if (string.IsNullOrWhiteSpace(proposal.EmployeeId))
                return await MarkNeedsReviewAsync(proposal, request,
                    "The proposal has no Employee ID. Refresh the check and review it again.",
                    cancellationToken);

            if (!string.Equals(parsedRow.EmployeeId, proposal.EmployeeId, StringComparison.OrdinalIgnoreCase))
                return await MarkNeedsReviewAsync(proposal, request,
                    "The Employee ID in the sheet row no longer matches the proposal. Refresh the check and review it again.",
                    cancellationToken);

            var matchingRows = parsedSheet.Rows.Values
                .Where(row =>
                    !string.IsNullOrWhiteSpace(row.EmployeeId) &&
                    string.Equals(row.EmployeeId, proposal.EmployeeId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (matchingRows.Count != 1)
                return await MarkNeedsReviewAsync(proposal, request,
                    "The Employee ID must appear exactly once in the sheet. Refresh the check and review it again.",
                    cancellationToken);

            var allEmployees = await employees.GetAllIncludingArchivedAsync(cancellationToken);
            if (allEmployees.Any(existing =>
                string.Equals(existing.EmployeeId, proposal.EmployeeId, StringComparison.OrdinalIgnoreCase)))
                return await MarkNeedsReviewAsync(proposal, request,
                    "The Employee ID is already assigned to an employee, including archived records. Resolve it manually.",
                    cancellationToken);

            if (allEmployees.Any(existing =>
                EmployeeSheetRowMapper.NormalizeIdentityName(existing.FullName) ==
                EmployeeSheetRowMapper.NormalizeIdentityName(parsedRow.FullName) &&
                existing.PermitType == parsedRow.PermitType))
                return await MarkNeedsReviewAsync(proposal, request,
                    "An employee with this name and permit type already exists. Resolve the identity before creating another record.",
                    cancellationToken);

            var created = await sender.Send(new CreateEmployeeCommand(
                parsedRow.FullName,
                parsedRow.Sex!.Value,
                parsedRow.PermitType!.Value,
                parsedRow.PermitExpiryDate,
                parsedRow.Subsidiary!.Value,
                parsedRow.Qualifications,
                parsedRow.RenewalDecision,
                request.ReviewedByUserId,
                parsedRow.EmployeeId), cancellationToken);
            if (!created.IsSuccess || created.Value is null)
            {
                var creationNote = created.Errors.Count > 0
                    ? $"Employee creation failed: {string.Join(" ", created.Errors)}"
                    : "Employee creation failed. Resolve the identity and retry the proposal.";
                return await MarkNeedsReviewAsync(proposal, request, creationNote, cancellationToken);
            }

            if (!string.Equals(created.Value.EmployeeId, parsedRow.EmployeeId, StringComparison.Ordinal))
                return await MarkNeedsReviewAsync(proposal, request,
                    "The created employee's Employee ID does not match the sheet row. Resolve the identity manually.",
                    cancellationToken);

            proposal.EmployeeId = created.Value.EmployeeId;
            proposal.EmployeeRecordId = created.Value.Id;
        }
        else if (employee is not null)
        {
            var updated = await sender.Send(new UpdateEmployeeCommand(
                employee.Id,
                parsedRow.FullName,
                parsedRow.Sex!.Value,
                parsedRow.PermitType!.Value,
                parsedRow.PermitExpiryDate,
                parsedRow.Subsidiary!.Value,
                parsedRow.Qualifications,
                parsedRow.RenewalDecision ?? RenewalDecision.Pending,
                request.ReviewedByUserId), cancellationToken);
            if (!updated.IsSuccess)
                return Result<EmployeeSheetProposalDto>.Fail(updated.Errors);
        }

        proposal.Status = EmployeeSheetProposalStatus.Approved;
        proposal.ReviewedByUserId = request.ReviewedByUserId;
        proposal.ReviewedAt = DateTimeOffset.UtcNow;
        proposal.ReviewNote = request.ReviewNote;
        if (proposal.Type == EmployeeSheetProposalType.NewEmployeeWithExistingId)
        {
            try
            {
                await proposals.SaveDecisionWithAuditAsync(
                    proposal,
                    CreateDecisionAudit(proposal, request),
                    cancellationToken);
            }
            catch (EmployeeSheetProposalDecisionPersistenceException exception)
            {
                proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
                proposal.EmployeeRecordId = null;
                var recoveryNote =
                    $"The employee was created, but proposal persistence failed. Manual review is required; do not rely on matching Employee ID to link the record. {exception.InnerException?.Message}";
                proposal.ReviewNote = recoveryNote.Length <= 1000
                    ? recoveryNote
                    : recoveryNote[..1000];
                await proposals.SaveChangesAsync(cancellationToken);
                return Result<EmployeeSheetProposalDto>.Fail(proposal.ReviewNote);
            }
        }
        else
        {
            await AddDecisionAuditAsync(proposal, request, cancellationToken);
            await proposals.SaveChangesAsync(cancellationToken);
        }
        return Result<EmployeeSheetProposalDto>.Success(EmployeeSheetProposalSnapshot.ToDto(proposal));
    }

    private async Task<Result<EmployeeSheetProposalDto>> MarkNeedsReviewAsync(
        EmployeeSheetProposal proposal,
        ReviewEmployeeSheetProposalCommand request,
        string note,
        CancellationToken cancellationToken)
    {
        proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
        proposal.LastDetectedAt = DateTimeOffset.UtcNow;
        proposal.ReviewNote = note;
        await proposals.SaveChangesAsync(cancellationToken);
        return Result<EmployeeSheetProposalDto>.Fail(note);
    }

    private async Task AddDecisionAuditAsync(
        EmployeeSheetProposal proposal,
        ReviewEmployeeSheetProposalCommand request,
        CancellationToken cancellationToken)
    {
        await proposals.AddAuditLogAsync(CreateDecisionAudit(proposal, request), cancellationToken);
    }

    private static AuditLog CreateDecisionAudit(
        EmployeeSheetProposal proposal,
        ReviewEmployeeSheetProposalCommand request) =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityType = "EmployeeSheetProposal",
            EntityId = proposal.Id.ToString(),
            Action = request.Approve ? "Approved" : "Rejected",
            PerformedByUserId = request.ReviewedByUserId,
            PerformedAt = DateTimeOffset.UtcNow,
            Changes = JsonSerializer.Serialize(new
            {
                proposal.Type,
                proposal.EmployeeId,
                proposal.DatabaseValuesJson,
                proposal.ProposedValuesJson,
                proposal.LatestDatabaseValuesJson,
                proposal.LatestProposedValuesJson,
                request.ReviewNote
            })
        };

    private static string GetCurrentSnapshotHash(
        IReadOnlyList<GoogleSheetRow> rows) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
                rows.OrderBy(row => row.RowNumber).Select(row => new { row.RowNumber, row.Values })))));

    private static Task<string> GetCurrentSnapshotHashAsync(
        IReadOnlyList<GoogleSheetRow> rows,
        CancellationToken cancellationToken) => Task.FromResult(GetCurrentSnapshotHash(rows));
}
