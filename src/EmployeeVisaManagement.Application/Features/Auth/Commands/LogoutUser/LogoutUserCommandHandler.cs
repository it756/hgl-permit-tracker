using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;
using EmployeeVisaManagement.Application.Features.Auth.Commands.LogoutUser;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.LogoutUser;

public class LogoutCommandHandler(
    IContextRepository contextRepository,
    ITokenService tokenService)
    : IRequestHandler<LogoutUserCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        LogoutUserCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Result<bool>.Fail("Refresh Token Required");

        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);

        var storedToken = await contextRepository.GetRefreshTokenByHashAsync(
            tokenHash,
            cancellationToken);

        if (storedToken is not null && storedToken.RevokedAt is null)
        {
            storedToken.RevokedAt = DateTimeOffset.UtcNow;

            await contextRepository.UpdateAsync(
                storedToken,
                cancellationToken);
        }

        return Result<bool>.Success(true);
    }
}