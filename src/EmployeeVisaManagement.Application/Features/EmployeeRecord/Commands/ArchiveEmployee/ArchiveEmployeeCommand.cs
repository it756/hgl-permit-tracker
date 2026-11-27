using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.ArchiveEmployee;

public sealed record ArchiveEmployeeCommand(
    Guid Id,
    string ArchivedByUserId
) : IRequest<Result<bool>>;
