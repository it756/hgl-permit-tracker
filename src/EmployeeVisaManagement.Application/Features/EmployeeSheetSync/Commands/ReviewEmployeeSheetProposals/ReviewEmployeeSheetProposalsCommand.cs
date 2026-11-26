using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposals;

public sealed record ReviewEmployeeSheetProposalsCommand(
    IReadOnlyCollection<Guid> ProposalIds,
    bool Approve,
    string? ReviewNote,
    string ReviewedByUserId)
    : IRequest<Result<EmployeeSheetProposalBulkReviewDto>>;