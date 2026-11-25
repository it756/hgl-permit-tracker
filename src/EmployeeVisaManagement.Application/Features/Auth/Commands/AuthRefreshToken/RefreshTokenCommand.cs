using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.AuthRefreshToken;

public record RefreshTokenCommand(string RefreshToken)
    : IRequest<Result<AuthResult>>;