using MediatR;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.ReactivateUser;

public sealed record ReactivateUserCommand(
    string UserId,
    string ChangedByUserId) : IRequest<Result<UserDto>>;
