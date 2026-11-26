using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ResolveEmployeeSheetProposal;

public sealed class ResolveEmployeeSheetProposalHandler(
    IEmployeeSheetProposalRepository proposals,
    IEmployeeRepository employees,
    IGoogleSheetsGateway sheets,
    IEmployeeSheetSyncCheckLock checkLock)
    : IRequestHandler<ResolveEmployeeSheetProposalCommand, Result<EmployeeSheetProposalDto>>
{
    public async Task<Result<EmployeeSheetProposalDto>> Handle(
        ResolveEmployeeSheetProposalCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ResolvedByUserId))
            return Result<EmployeeSheetProposalDto>.Fail("The authenticated user could not be determined.");
        if (string.IsNullOrWhiteSpace(request.EmployeeId))
            return Result<EmployeeSheetProposalDto>.Fail("A target EmployeeID is required.");

        await using var checkLease = await checkLock.AcquireAsync(cancellationToken);
        var proposal = await proposals.GetByIdAsync(request.ProposalId, cancellationToken);
        if (proposal is null)
            return Result<EmployeeSheetProposalDto>.Fail("Proposal not found.");
        if (proposal.Type != EmployeeSheetProposalType.UnmatchedEmployee ||
            proposal.Status is not (EmployeeSheetProposalStatus.PendingReview or EmployeeSheetProposalStatus.NeedsReview))
            return Result<EmployeeSheetProposalDto>.Fail("Only unmatched employee proposals awaiting review can be resolved.");

        var employeeList = await employees.GetAllAsync(cancellationToken);
        var target = employeeList.FirstOrDefault(employee =>
            string.Equals(employee.EmployeeId, request.EmployeeId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target is null)
            return Result<EmployeeSheetProposalDto>.Fail("The selected EmployeeID does not exist in the database.");

        var rows = await sheets.ReadRowsAsync(cancellationToken);
        var parsedSheet = EmployeeSheetImportAnalyzer.ParseRows(rows);
        var matchingRows = parsedSheet.Rows.Values
            .Where(row => string.Equals(row.EmployeeId, proposal.EmployeeId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matchingRows.Count != 1)
            return await MarkNeedsReviewAsync(proposal,
                "The unmatched ID is no longer present exactly once in the sheet. Run a fresh check and review the current rows.",
                cancellationToken);

        var sourceRow = matchingRows[0];
        if (sourceRow.Errors.Count > 0)
            return await MarkNeedsReviewAsync(proposal,
                "The sheet row has validation errors. Correct them and run a fresh check before resolving the ID.",
                cancellationToken);

        var sourceValues = EmployeeSheetProposalSnapshot.SheetValues(sourceRow);
        var sourceFingerprint = EmployeeSheetProposalSnapshot.Fingerprint(sourceValues);
        var expectedFingerprint = proposal.Status == EmployeeSheetProposalStatus.NeedsReview
            ? proposal.LatestProposedFingerprint ?? proposal.ProposedFingerprint
            : proposal.ProposedFingerprint;
        if (sourceFingerprint != expectedFingerprint)
        {
            proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
            proposal.LatestProposedValuesJson = sourceValues;
            proposal.LatestProposedFingerprint = sourceFingerprint;
            proposal.LatestSnapshotHash = CurrentSnapshotHash(rows);
            proposal.LastDetectedAt = DateTimeOffset.UtcNow;
            proposal.ReviewNote = "The sheet row changed after it was flagged. Review the latest values before linking it.";
            await proposals.SaveChangesAsync(cancellationToken);
            return Result<EmployeeSheetProposalDto>.Fail(proposal.ReviewNote);
        }

        var targetAlreadyInSheet = parsedSheet.Rows.Values.Any(row =>
            row.RowNumber != sourceRow.RowNumber &&
            string.Equals(row.EmployeeId, target.EmployeeId, StringComparison.OrdinalIgnoreCase));
        if (targetAlreadyInSheet)
            return Result<EmployeeSheetProposalDto>.Fail("The selected EmployeeID already appears in another sheet row.");

        var oldEmployeeId = proposal.EmployeeId;
        try
        {
            await sheets.WriteEmployeeIdsAsync(
                [new(sourceRow.RowNumber, parsedSheet.Header.EmployeeId + 1, target.EmployeeId)],
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            proposal.ReviewNote = $"The ID could not be written to the sheet. Try resolving the proposal again. {exception.Message}";
            await proposals.SaveChangesAsync(cancellationToken);
            return Result<EmployeeSheetProposalDto>.Fail(proposal.ReviewNote);
        }

        proposal.EmployeeId = target.EmployeeId;
        proposal.EmployeeRecordId = target.Id;
        proposal.SheetRowNumber = sourceRow.RowNumber;
        proposal.Status = EmployeeSheetProposalStatus.Resolved;
        proposal.ReviewedByUserId = request.ResolvedByUserId;
        proposal.ReviewedAt = DateTimeOffset.UtcNow;
        proposal.ReviewNote = $"Linked sheet row to {target.EmployeeId}. Employee field differences remain subject to a separate review proposal.";
        await proposals.AddAuditLogAsync(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = "EmployeeSheetProposal",
            EntityId = proposal.Id.ToString(),
            Action = "IdentityResolved",
            PerformedByUserId = request.ResolvedByUserId,
            PerformedAt = proposal.ReviewedAt.Value,
            Changes = JsonSerializer.Serialize(new
            {
                PreviousEmployeeId = oldEmployeeId,
                LinkedEmployeeId = target.EmployeeId,
                proposal.SheetRowNumber
            })
        }, cancellationToken);
        await proposals.SaveChangesAsync(cancellationToken);

        return Result<EmployeeSheetProposalDto>.Success(EmployeeSheetProposalSnapshot.ToDto(proposal));
    }

    private async Task<Result<EmployeeSheetProposalDto>> MarkNeedsReviewAsync(
        EmployeeSheetProposal proposal,
        string message,
        CancellationToken cancellationToken)
    {
        proposal.Status = EmployeeSheetProposalStatus.NeedsReview;
        proposal.LastDetectedAt = DateTimeOffset.UtcNow;
        proposal.ReviewNote = message;
        await proposals.SaveChangesAsync(cancellationToken);
        return Result<EmployeeSheetProposalDto>.Fail(message);
    }

    private static string CurrentSnapshotHash(IReadOnlyList<GoogleSheetRow> rows)
    {
        var snapshot = rows
            .OrderBy(row => row.RowNumber)
            .Select(row => new { row.RowNumber, row.Values });
        var json = JsonSerializer.Serialize(snapshot);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash);
    }
}
