using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.SetUserRole;

public sealed record SetUserRoleCommand(string UserId, string Role, string ChangedByUserId)
    : IRequest<Result<UserDto>>;
