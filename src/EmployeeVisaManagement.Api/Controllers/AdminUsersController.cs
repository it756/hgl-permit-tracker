using EmployeeVisaManagement.Application.DTOs;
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
}

public sealed class SetUserRoleRequest
{
    public string Role { get; set; } = string.Empty;
}
