using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.Auth.Commands.AuthRefreshToken;
using EmployeeVisaManagement.Application.Features.Auth.Commands.LoginUser;
using EmployeeVisaManagement.Application.Features.Auth.Commands.LogoutUser;
using EmployeeVisaManagement.Application.Features.Auth.Commands.RegisterUser;
using EmployeeVisaManagement.Application.Features.Auth.Queries.GetUserInfo;
using EmployeeVisaManagement.Shared.Responses;
using EmployeeVisaManagement.Shared;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class AuthController(IMediator mediator, IWebHostEnvironment environment) : ControllerBase
{
    private const string RefreshTokenCookiePath = "/api/v1/Auth";

    [HttpPost("register")]
    [EnableRateLimiting("PublicAuthPolicy")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterUserCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(command, cancellationToken);

        if (!result.IsSuccess)
            {
            return BadRequest(
                ApiResponse<UserDto>.Failure(
                    "Validation Failed",
                    result.Errors));
            }

        return StatusCode(201,
            ApiResponse<UserDto>.Success(
                result.Value!,
                "User Registration Successful"));
    }

    [HttpPost("login")]
    [EnableRateLimiting("PublicAuthPolicy")]
    public async Task<IActionResult> Login(
        [FromBody] LoginUserCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(command, cancellationToken);

        if (!result.IsSuccess)
        {
            return Unauthorized(
            ApiResponse<LoginDto>.Failure(
                "Authentication Failed",
                result.Errors));
        }

        SetRefreshTokenCookie(result.Value!.RefreshToken!);

        return Ok(
            ApiResponse<LoginDto>.Success(ToLoginDto(result.Value!),
                "Login Successful"));
    }


    [HttpPost("refresh")]
    [AllowAnonymous]
        public async Task<IActionResult> RefreshToken(
            CancellationToken cancellationToken)
        {
            var Token = Request.Cookies["refreshToken"];

            if (string.IsNullOrWhiteSpace(Token))
            {
                return Unauthorized(
                    ApiResponse<LoginDto>.Failure(
                        "Refresh Token Required",
                        null));
            }

            var command = new RefreshTokenCommand(Token);

            var result = await mediator.Send(command, cancellationToken);

            if (!result.IsSuccess)
            {
                return Unauthorized(
                    ApiResponse<LoginDto>.Failure(
                        "Authentication Failed",
                        result.Errors));
            }

            SetRefreshTokenCookie(result.Value!.RefreshToken!);

            return Ok(
                ApiResponse<LoginDto>.Success(
                    ToLoginDto(result.Value!),
                    "Token Refresh Successfully"));
    }
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        var refreshToken = Request.Cookies["refreshToken"];

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var command = new LogoutUserCommand(refreshToken);

            await mediator.Send(command, cancellationToken);
        }

        Response.Cookies.Delete("refreshToken", CreateRefreshTokenCookieOptions());

        return Ok(
            ApiResponse<bool>.Success(
                true,
                "Logout Successful"));
    }
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetUserInfo(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))return Unauthorized(ApiResponse<UserDto>.Failure("User not Authenticated",null));

        var result = await mediator.Send(new GetUserInfoQuery(userId), cancellationToken);

        if (!result.IsSuccess)
            return NotFound(ApiResponse<UserDto>.Failure("User Not Found",result.Errors));

        return Ok(
            ApiResponse<UserDto>.Success(
                result.Value!,
                "User Information Retrieved Successfully"));
    }


    private void SetRefreshTokenCookie(string refreshToken)
    {
        var options = CreateRefreshTokenCookieOptions();
        options.Expires = DateTimeOffset.UtcNow.AddDays(7);
        Response.Cookies.Append("refreshToken", refreshToken, options);
    }

    private CookieOptions CreateRefreshTokenCookieOptions()
    {
        var isDevelopment = environment.IsDevelopment();
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = !isDevelopment || Request.IsHttps,
            SameSite = isDevelopment ? SameSiteMode.Lax : SameSiteMode.None,
            Path = RefreshTokenCookiePath
        };
    }

    private static LoginDto ToLoginDto(AuthResult r) => new ()
        {
           AccessToken = r.AccessToken,
           ExpiresIn = r.ExpiresIn,
           User = r.User
        };
}
