using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using EmployeeVisaManagement.Application.Interfaces;
using MediatR;
using EmployeeVisaManagement.Application.Features.Auth.Commands.RegisterUser;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.RegisterUser;

public sealed class RegisterUserCommandHandler(
    IIdentityService identityService)
    : IRequestHandler<RegisterUserCommand, Result<UserDto>>
{
    private const string AllowedDomain = "harvestgl.net";

    public async Task<Result<UserDto>> Handle(RegisterUserCommand request,
CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.FullName))
            errors.Add("Full name is required.");

        if (string.IsNullOrWhiteSpace(request.Email))
            errors.Add("Email address is required.");

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim();
            var atIndex = email.LastIndexOf('@');

            if (atIndex <= 0 ||
                !string.Equals(
                    email[(atIndex + 1)..],
                    AllowedDomain,
                    StringComparison.OrdinalIgnoreCase))
            {
                errors.Add("Only @harvestgl.net email addresses are allowed.");
            }
        }

        if (string.IsNullOrWhiteSpace(request.Password))
            errors.Add("Password is required.");

        if (request.Password != request.ConfirmPassword)
            errors.Add("Passwords do not match.");

        if (errors.Count > 0)
            return Result<UserDto>.Fail(errors);

        var fullName = request.FullName.Trim();
        var emailAddress = request.Email.Trim().ToLowerInvariant();

        if (await identityService.EmailExistsAsync(
            emailAddress))
        {
            errors.Add("An account with this email already exists.");
            return Result<UserDto>.Fail(errors);
        }

        var initials = InitialsGenerator.Generate(fullName);

        var result = await identityService.CreateUserAsync(
        fullName,
        emailAddress,
        request.Password,
        initials);

        if (result.User is null)
        {
            errors.AddRange(result.Errors);
            return Result<UserDto>.Fail(errors);
        }

        return Result<UserDto>.Success(result.User);
        }
}