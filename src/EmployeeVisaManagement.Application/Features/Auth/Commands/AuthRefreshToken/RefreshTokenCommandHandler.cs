using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.AuthRefreshToken;

public class RefreshTokenCommandHandler(
    IContextRepository contextRepository,
    IIdentityService identityService,
    ITokenService tokenService,
    ILogger<RefreshTokenCommandHandler> logger)
    : IRequestHandler<RefreshTokenCommand, Result<AuthResult>>
{
    // public async Task<Result<AuthResult>> Handle(
    //     RefreshTokenCommand request,
    //     CancellationToken cancellationToken)
    // {
    //     if (string.IsNullOrWhiteSpace(request.RefreshToken))
    //         return Result<AuthResult>.Fail("Refresh Token Required");

    //     var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);

    //     var storedToken = await contextRepository.GetRefreshTokenByHashAsync(
    //         tokenHash,
    //         cancellationToken);

    //     if (storedToken is null || !storedToken.IsActive)
    //         return Result<AuthResult>.Fail("Authentication Failed");

    //     var user = await identityService.GetUserByIdAsync(storedToken.UserId);

    //     if (user is null)
    //         return Result<AuthResult>.Fail("User Not Found");

    //     var now = DateTimeOffset.UtcNow;

    //     // Generate new tokens.
    //     var accessToken = tokenService.GenerateAccessToken(
    //         user.Id,
    //         user.FullName,
    //         user.Email,
    //         user.Roles,
    //         user.SecurityStamp);

    //     var refreshToken = tokenService.GenerateRefreshToken();

    //     var refreshTokenExpiryDays = now.AddDays(7);

    //     var newRefreshToken = new RefreshToken
    //     {
    //         Id = Guid.NewGuid(),
    //         UserId = user.Id,
    //         TokenHash = tokenService.HashRefreshToken(refreshToken),
    //         CreatedAt = now,
    //         ExpiresAt = refreshTokenExpiryDays
    //     };

    //     var isRotated = await contextRepository.RotateRefreshTokenAsync(
    //     storedToken,
    //     newRefreshToken,
    //     cancellationToken);

    //     if (!isRotated)
    //         return Result<AuthResult>.Fail("Authentication Failed");

    //     return Result<AuthResult>.Success(new AuthResult
    //     {
    //         AccessToken = accessToken,
    //         RefreshToken = refreshToken,
    //         ExpiresIn = tokenService.AccessTokenLifetimeSeconds,
    //         User = user
    //     });
    // }


    public async Task<Result<AuthResult>> Handle(
        RefreshTokenCommand request,
        CancellationToken cancellationToken)
    {
        var totalTimer = Stopwatch.StartNew();

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Result<AuthResult>.Fail("Refresh Token Required");

        var stageTimer = Stopwatch.StartNew();

        logger.LogWarning(
        "DIAGNOSTIC: RefreshTokenCommandHandler entered");

        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);

        logger.LogInformation(
            "Auth.RefreshToken.HashCompleted DurationMs={DurationMs}",
            stageTimer.Elapsed.TotalMilliseconds);

        stageTimer.Restart();

        var storedToken = await contextRepository.GetRefreshTokenByHashAsync(
            tokenHash,
            cancellationToken);

        logger.LogInformation(
            "Auth.RefreshToken.LookupCompleted DurationMs={DurationMs}",
            stageTimer.Elapsed.TotalMilliseconds);

        if (storedToken is null || !storedToken.IsActive)
            return Result<AuthResult>.Fail("Authentication Failed");

        stageTimer.Restart();

        var user = await identityService.GetUserByIdAsync(storedToken.UserId);

        logger.LogInformation(
            "Auth.RefreshToken.UserRetrieved DurationMs={DurationMs}",
            stageTimer.Elapsed.TotalMilliseconds);

        if (user is null || !user.IsApproved || !user.IsActive)
            return Result<AuthResult>.Fail("User Not Found");

        stageTimer.Restart();

        var now = DateTimeOffset.UtcNow;

        var accessToken = tokenService.GenerateAccessToken(
            user.Id,
            user.FullName,
            user.Email,
            user.Roles,
            user.SecurityStamp);

        var refreshToken = tokenService.GenerateRefreshToken();

        var refreshTokenExpiryDays = now.AddDays(7);

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenService.HashRefreshToken(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshTokenExpiryDays
        };

        logger.LogInformation(
            "Auth.RefreshToken.GenerationCompleted DurationMs={DurationMs}",
            stageTimer.Elapsed.TotalMilliseconds);

        stageTimer.Restart();

        var isRotated = await contextRepository.RotateRefreshTokenAsync(
            storedToken,
            newRefreshToken,
            cancellationToken);

        logger.LogInformation(
            "Auth.RefreshToken.RotationCompleted DurationMs={DurationMs} Success={Success}",
            stageTimer.Elapsed.TotalMilliseconds,
            isRotated);

        if (!isRotated)
            return Result<AuthResult>.Fail("Authentication Failed");

        logger.LogInformation(
            "Auth.RefreshToken.OperationCompleted DurationMs={DurationMs}",
            totalTimer.Elapsed.TotalMilliseconds);

        return Result<AuthResult>.Success(new AuthResult
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = tokenService.AccessTokenLifetimeSeconds,
            User = user
        });
    }

}
