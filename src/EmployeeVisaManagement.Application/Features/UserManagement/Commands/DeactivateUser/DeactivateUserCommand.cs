using MediatR;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.DeactivateUser;

public sealed record DeactivateUserCommand(
    string UserId,
    string ChangedByUserId) : IRequest<Result<UserDto>>;
