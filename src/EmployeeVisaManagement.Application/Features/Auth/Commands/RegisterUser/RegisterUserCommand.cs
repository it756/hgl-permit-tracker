using MediatR;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;


namespace EmployeeVisaManagement.Application.Features.Auth.Commands.RegisterUser;

public record RegisterUserCommand(string FullName, string Email, string Password, string ConfirmPassword) : IRequest<Result<UserDto>>;