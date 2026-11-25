using System.Diagnostics.CodeAnalysis;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.LoginUser;

public record LoginUserCommand(string Email, string Password, bool RememberMe = true) : IRequest<Result<AuthResult>>;
