using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ResolveEmployeeSheetProposal;

public sealed record ResolveEmployeeSheetProposalCommand(
    Guid ProposalId,
    string EmployeeId,
    string ResolvedByUserId)
    : IRequest<Result<EmployeeSheetProposalDto>>;