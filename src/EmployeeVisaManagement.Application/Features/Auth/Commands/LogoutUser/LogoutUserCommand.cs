using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.LogoutUser;

public record LogoutUserCommand(string RefreshToken)
    : IRequest<Result<bool>>;