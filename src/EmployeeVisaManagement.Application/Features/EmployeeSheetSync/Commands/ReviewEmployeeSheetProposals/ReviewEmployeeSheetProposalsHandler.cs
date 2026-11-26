using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposal;
namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposals;

public sealed class ReviewEmployeeSheetProposalsHandler(ISender sender)
    : IRequestHandler<ReviewEmployeeSheetProposalsCommand, Result<EmployeeSheetProposalBulkReviewDto>>
{
    public async Task<Result<EmployeeSheetProposalBulkReviewDto>> Handle(
        ReviewEmployeeSheetProposalsCommand request,
        CancellationToken cancellationToken)
    {
        if (request.ProposalIds.Count == 0 || request.ProposalIds.Distinct().Count() != request.ProposalIds.Count)
            return Result<EmployeeSheetProposalBulkReviewDto>.Fail("Select one or more distinct proposal IDs.");

        var result = new EmployeeSheetProposalBulkReviewDto();
        foreach (var proposalId in request.ProposalIds)
        {
            var review = await sender.Send(new ReviewEmployeeSheetProposalCommand(
                proposalId,
                request.Approve,
                request.ReviewNote,
                request.ReviewedByUserId), cancellationToken);
            result.Rows.Add(new EmployeeSheetProposalBulkReviewRowDto
            {
                ProposalId = proposalId,
                IsSuccess = review.IsSuccess,
                Status = review.Value?.Status,
                Errors = [.. review.Errors]
            });
            if (review.IsSuccess)
                result.SucceededCount++;
            else
                result.FailedCount++;
        }

        return Result<EmployeeSheetProposalBulkReviewDto>.Success(result);
    }
}
