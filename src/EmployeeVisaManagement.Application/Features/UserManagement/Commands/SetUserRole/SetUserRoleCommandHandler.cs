using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Commands.SetUserRole;

public sealed class SetUserRoleCommandHandler(
    IIdentityService identityService,
    ILogger<SetUserRoleCommandHandler> logger)
    : IRequestHandler<SetUserRoleCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(
        SetUserRoleCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return Result<UserDto>.Fail("User ID is required.");

        var (user, errors) = await identityService.SetUserRoleAsync(
            request.ChangedByUserId, request.UserId, request.Role);
        if (user is null)
            return Result<UserDto>.Fail(errors);

        logger.LogInformation(
            "{EventName} completed for {TargetUserId} by {ActorUserId} with {AssignedRole}",
            "Identity.UserRole.Changed", request.UserId, request.ChangedByUserId, request.Role);
        return Result<UserDto>.Success(user);
    }
}
