using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposal;

public sealed record ReviewEmployeeSheetProposalCommand(
    Guid ProposalId,
    bool Approve,
    string? ReviewNote,
    string ReviewedByUserId)
    : IRequest<Result<EmployeeSheetProposalDto>>;