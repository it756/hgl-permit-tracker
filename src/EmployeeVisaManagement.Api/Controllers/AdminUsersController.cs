using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.UserManagement.Commands.DeactivateUser;
using EmployeeVisaManagement.Application.Features.UserManagement.Commands.ReactivateUser;
using EmployeeVisaManagement.Application.Features.UserManagement.Commands.SetUserRole;
using EmployeeVisaManagement.Application.Features.UserManagement.Queries.ListUsers;
using EmployeeVisaManagement.Shared.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Roles = "Admin HR")]
public sealed class AdminUsersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListUsers(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ListUsersQuery(), cancellationToken);
        return Ok(ApiResponse<List<UserDto>>.Success(result.Value!, "Users retrieved."));
    }

    [HttpPut("{userId}/role")]
    public async Task<IActionResult> SetRole(
        string userId,
        [FromBody] SetUserRoleRequest request,
        CancellationToken cancellationToken)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
            return Unauthorized(ApiResponse<UserDto>.Failure("User not authenticated.", null));

        var result = await mediator.Send(
            new SetUserRoleCommand(userId, request.Role, actorUserId), cancellationToken);
        if (!result.IsSuccess)
        {
            var isMissingUser = result.Errors.Contains("User not found.");
            var isForbiddenRoleChange = result.Errors.Any(error =>
                error.Contains("primary Admin HR", StringComparison.OrdinalIgnoreCase));
            return isMissingUser
                ? NotFound(ApiResponse<UserDto>.Failure("User not found.", result.Errors))
                : isForbiddenRoleChange
                    ? StatusCode(StatusCodes.Status403Forbidden,
                        ApiResponse<UserDto>.Failure("This Admin HR account cannot perform that role change.", result.Errors))
                : BadRequest(ApiResponse<UserDto>.Failure("User role could not be changed.", result.Errors));
        }

        return Ok(ApiResponse<UserDto>.Success(result.Value!, "User role updated."));
    }

    [HttpPut("{userId}/status")]
    public async Task<IActionResult> SetStatus(
        string userId,
        [FromBody] SetUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (request.IsActive is null)
            return BadRequest(ApiResponse<UserDto>.Failure("Account status is required.", null));

        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
            return Unauthorized(ApiResponse<UserDto>.Failure("User not authenticated.", null));

        var result = request.IsActive.Value
            ? await mediator.Send(new ReactivateUserCommand(userId, actorUserId), cancellationToken)
            : await mediator.Send(new DeactivateUserCommand(userId, actorUserId), cancellationToken);
        if (!result.IsSuccess)
        {
            var isMissingUser = result.Errors.Contains("User not found.");
            var isForbidden = result.Errors.Any(error =>
                error.Contains("primary Admin HR", StringComparison.OrdinalIgnoreCase) ||
                error.Contains("own account", StringComparison.OrdinalIgnoreCase) ||
                error.Contains("Only Admin HR", StringComparison.OrdinalIgnoreCase));
            if (isMissingUser)
                return NotFound(ApiResponse<UserDto>.Failure("User not found.", result.Errors));
            if (isForbidden)
                return StatusCode(StatusCodes.Status403Forbidden,
                    ApiResponse<UserDto>.Failure("The account status cannot be changed.", result.Errors));
            return BadRequest(ApiResponse<UserDto>.Failure("User account status could not be changed.", result.Errors));
        }

        return Ok(ApiResponse<UserDto>.Success(
            result.Value!,
            request.IsActive.Value ? "User account reactivated." : "User account deactivated."));
    }
}

public sealed class SetUserRoleRequest
{
    public string Role { get; set; } = string.Empty;
}

public sealed class SetUserStatusRequest
{
    public bool? IsActive { get; set; }
}
