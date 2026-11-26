using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.GetEmployeeSheetSyncHistory;

public sealed class GetEmployeeSheetSyncHistoryHandler(IEmployeeSheetSyncRunRepository syncRuns)
    : IRequestHandler<GetEmployeeSheetSyncHistoryQuery, Result<List<EmployeeSheetSyncRunDto>>>
{
    public async Task<Result<List<EmployeeSheetSyncRunDto>>> Handle(
        GetEmployeeSheetSyncHistoryQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Count is < 1 or > 200)
            return Result<List<EmployeeSheetSyncRunDto>>.Fail("Count must be between 1 and 200.");

        var runs = await syncRuns.GetLatestAsync(request.Count, cancellationToken);
        return Result<List<EmployeeSheetSyncRunDto>>.Success(runs.Select(run => new EmployeeSheetSyncRunDto
        {
            Id = run.Id,
            Trigger = run.Trigger,
            Status = run.Status,
            TriggeredByUserId = run.TriggeredByUserId,
            StartedAt = run.StartedAt,
            CompletedAt = run.CompletedAt,
            SnapshotHash = run.SnapshotHash,
            DataRowCount = run.DataRowCount,
            ModifiedCount = run.ModifiedCount,
            UnchangedCount = run.UnchangedCount,
            UnmatchedCount = run.UnmatchedCount,
            MissingCount = run.MissingCount,
            InvalidCount = run.InvalidCount,
            DuplicateCount = run.DuplicateCount,
            CreatedProposalCount = run.CreatedProposalCount,
            FlaggedProposalCount = run.FlaggedProposalCount,
            FailureMessage = run.FailureMessage
        }).ToList());
    }
}
