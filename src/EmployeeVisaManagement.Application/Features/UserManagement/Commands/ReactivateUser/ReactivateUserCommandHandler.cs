using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.ReactivateUser;

public sealed class ReactivateUserCommandHandler(
    IIdentityService identityService,
    ILogger<ReactivateUserCommandHandler> logger)
    : IRequestHandler<ReactivateUserCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(
        ReactivateUserCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return Result<UserDto>.Fail("User ID is required.");

        var (user, errors) = await identityService.ReactivateUserAsync(
            request.ChangedByUserId,
            request.UserId);
        if (user is null)
            return Result<UserDto>.Fail(errors);

        logger.LogInformation(
            "{EventName} completed for {TargetUserId} by {ActorUserId}",
            "Identity.User.Reactivated",
            request.UserId,
            request.ChangedByUserId);
        return Result<UserDto>.Success(user);
    }
}
