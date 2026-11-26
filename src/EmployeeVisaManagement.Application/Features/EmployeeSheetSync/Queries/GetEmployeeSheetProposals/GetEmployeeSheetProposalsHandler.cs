using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.GetEmployeeSheetProposals;

public sealed class GetEmployeeSheetProposalsHandler(IEmployeeSheetProposalRepository proposals)
    : IRequestHandler<GetEmployeeSheetProposalsQuery, Result<List<EmployeeSheetProposalDto>>>
{
    public async Task<Result<List<EmployeeSheetProposalDto>>> Handle(
        GetEmployeeSheetProposalsQuery request,
        CancellationToken cancellationToken)
    {
        var all = await proposals.GetAllAsync(cancellationToken);
        var filtered = request.Status.HasValue
            ? all.Where(proposal => proposal.Status == request.Status.Value)
            : all.Where(proposal => proposal.Status is
                EmployeeSheetProposalStatus.PendingReview or
                EmployeeSheetProposalStatus.NeedsReview);
        return Result<List<EmployeeSheetProposalDto>>.Success(
            filtered.Select(EmployeeSheetProposalSnapshot.ToDto).ToList());
    }
}
