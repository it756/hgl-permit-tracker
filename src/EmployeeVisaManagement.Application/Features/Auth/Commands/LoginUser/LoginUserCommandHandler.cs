using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.Auth.Commands.LoginUser;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.LoginUser;

public class LoginUserCommandHandler(
    IIdentityService identityService,
    ITokenService tokenService,
    IContextRepository contextRepository)
    : IRequestHandler<LoginUserCommand, Result<AuthResult>>
{
    public async Task<Result<AuthResult>> Handle(
        LoginUserCommand request,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.Email))
            errors.Add("Email address is required.");

        if (string.IsNullOrWhiteSpace(request.Password))
            errors.Add("Password is required.");
        if (errors.Any())
        {
            return Result<AuthResult>.Fail(errors);   
        }  
        
        var email = request.Email.Trim().ToLowerInvariant();

        var authentication = await identityService.AuthenticateAsync(
            email,
            request.Password);

        if (authentication.FailureReason is { } failureReason)
        {
            errors.Add(failureReason switch
            {
                LoginFailureReason.AccountPendingApproval =>
                    "Your account has not been approved yet. Please contact an administrator.",
                LoginFailureReason.AccountDeactivated =>
                    "Your account has been deactivated. Please contact an administrator to reactivate it.",
                _ => "Invalid email or password."
            });
            return Result<AuthResult>.Fail(errors);
        }

        var user = authentication.User!;
        var accessToken = tokenService.GenerateAccessToken(
            user.Id,
            user.FullName,
            user.Email,
            user.Roles,
            user.SecurityStamp);

        var refreshToken = tokenService.GenerateRefreshToken();

        var refreshTokenHash = tokenService.HashRefreshToken(refreshToken);

        var refreshTokenExpiryDays = DateTime.UtcNow.AddDays(7);

        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = refreshTokenExpiryDays
        };

        await contextRepository.AddAsync(refreshTokenEntity, cancellationToken);

        return Result<AuthResult>.Success(new AuthResult
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = tokenService.AccessTokenLifetimeSeconds,
            User = user
        });
    }
}
