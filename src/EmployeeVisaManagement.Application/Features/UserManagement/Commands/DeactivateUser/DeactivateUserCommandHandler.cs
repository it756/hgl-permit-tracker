using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.DeactivateUser;

public sealed class DeactivateUserCommandHandler(
    IIdentityService identityService,
    ILogger<DeactivateUserCommandHandler> logger)
    : IRequestHandler<DeactivateUserCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(
        DeactivateUserCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return Result<UserDto>.Fail("User ID is required.");

        var (user, errors) = await identityService.DeactivateUserAsync(
            request.ChangedByUserId,
            request.UserId);
        if (user is null)
            return Result<UserDto>.Fail(errors);

        logger.LogInformation(
            "{EventName} completed for {TargetUserId} by {ActorUserId}",
            "Identity.User.Deactivated",
            request.UserId,
            request.ChangedByUserId);
        return Result<UserDto>.Success(user);
    }
}
