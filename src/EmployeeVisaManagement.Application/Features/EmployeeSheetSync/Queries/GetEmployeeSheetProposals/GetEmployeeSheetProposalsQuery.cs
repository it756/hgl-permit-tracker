using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.GetEmployeeSheetProposals;

public sealed record GetEmployeeSheetProposalsQuery(EmployeeSheetProposalStatus? Status)
    : IRequest<Result<List<EmployeeSheetProposalDto>>>;