using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UnarchiveEmployee;

public sealed record UnarchiveEmployeeCommand(
    Guid Id,
    string UnarchivedByUserId
) : IRequest<Result<bool>>;
