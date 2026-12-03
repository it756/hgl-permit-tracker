using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.SetUserRole;

public sealed class SetUserRoleCommandHandler(
    IIdentityService identityService,
    INotificationService notifications,
    ILogger<SetUserRoleCommandHandler> logger)
    : IRequestHandler<SetUserRoleCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(
        SetUserRoleCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return Result<UserDto>.Fail("User ID is required.");

        var existingUser = await identityService.GetUserByIdAsync(request.UserId);
        var wasApproved = existingUser?.IsApproved == true;
        var (user, errors) = await identityService.SetUserRoleAsync(
            request.ChangedByUserId, request.UserId, request.Role);
        if (user is null)
            return Result<UserDto>.Fail(errors);

        if (!wasApproved && user.IsApproved && !string.IsNullOrWhiteSpace(user.Email))
        {
            try
            {
                await notifications.SendAccountApprovalEmailAsync(
                    user.Id,
                    user.Email,
                    user.FullName,
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "{EventName} failed for {TargetUserId} after account approval",
                    "Notification.AccountApproval.Failed",
                    user.Id);
            }
        }

        logger.LogInformation(
            "{EventName} completed for {TargetUserId} by {ActorUserId} with {AssignedRole}",
            "Identity.UserRole.Changed", request.UserId, request.ChangedByUserId, request.Role);
        return Result<UserDto>.Success(user);
    }
}
