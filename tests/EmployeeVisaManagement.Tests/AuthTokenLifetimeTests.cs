using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.Auth.Commands.AuthRefreshToken;
using EmployeeVisaManagement.Application.Features.Auth.Commands.LoginUser;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace EmployeeVisaManagement.Tests;

public sealed class AuthTokenLifetimeTests
{
    [Fact]
    public async Task Login_reports_the_configured_access_token_lifetime_in_seconds()
    {
        var user = CreateUser();
        var identity = new TestIdentityService(user);
        var tokens = new TestTokenService(accessTokenLifetimeSeconds: 900);
        var context = new TestContextRepository();
        var handler = new LoginUserCommandHandler(identity, tokens, context);

        var result = await handler.Handle(
            new LoginUserCommand(user.Email, "password"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(900, result.Value!.ExpiresIn);
    }

    [Fact]
    public async Task Refresh_reports_the_configured_access_token_lifetime_in_seconds()
    {
        var user = CreateUser();
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = "hash:active-refresh-token",
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)
        };
        var identity = new TestIdentityService(user);
        var tokens = new TestTokenService(accessTokenLifetimeSeconds: 900);
        var context = new TestContextRepository(refreshToken);
        var handler = new RefreshTokenCommandHandler(
            context,
            identity,
            tokens,
            NullLogger<RefreshTokenCommandHandler>.Instance);

        var result = await handler.Handle(
            new RefreshTokenCommand("active-refresh-token"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(900, result.Value!.ExpiresIn);
    }

    [Fact]
    public async Task Login_rejects_an_unapproved_user()
    {
        var user = CreateUser(isApproved: false);
        var handler = new LoginUserCommandHandler(
            new TestIdentityService(user),
            new TestTokenService(accessTokenLifetimeSeconds: 900),
            new TestContextRepository());

        var result = await handler.Handle(
            new LoginUserCommand(user.Email, "password"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("Your account has not been approved yet. Please contact an administrator.", result.Errors);
    }

    [Fact]
    public async Task Refresh_rejects_an_unapproved_user()
    {
        var user = CreateUser(isApproved: false);
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = "hash:active-refresh-token",
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)
        };
        var handler = new RefreshTokenCommandHandler(
            new TestContextRepository(refreshToken),
            new TestIdentityService(user),
            new TestTokenService(accessTokenLifetimeSeconds: 900),
            NullLogger<RefreshTokenCommandHandler>.Instance);

        var result = await handler.Handle(
            new RefreshTokenCommand("active-refresh-token"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("User Not Found", result.Errors);
    }

    [Fact]
    public async Task Login_rejects_a_deactivated_user()
    {
        var user = CreateUser(isActive: false);
        var handler = new LoginUserCommandHandler(
            new TestIdentityService(user),
            new TestTokenService(accessTokenLifetimeSeconds: 900),
            new TestContextRepository());

        var result = await handler.Handle(
            new LoginUserCommand(user.Email, "password"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("Your account has been deactivated. Please contact an administrator to reactivate it.", result.Errors);
    }

    [Fact]
    public async Task Login_returns_generic_error_for_invalid_credentials()
    {
        var user = CreateUser();
        var handler = new LoginUserCommandHandler(
            new TestIdentityService(
                user,
                LoginFailureReason.InvalidCredentials),
            new TestTokenService(accessTokenLifetimeSeconds: 900),
            new TestContextRepository());

        var result = await handler.Handle(
            new LoginUserCommand(user.Email, "wrong-password"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("Invalid email or password.", result.Errors);
    }

    [Fact]
    public async Task Refresh_rejects_a_deactivated_user()
    {
        var user = CreateUser(isActive: false);
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = "hash:active-refresh-token",
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)
        };
        var handler = new RefreshTokenCommandHandler(
            new TestContextRepository(refreshToken),
            new TestIdentityService(user),
            new TestTokenService(accessTokenLifetimeSeconds: 900),
            NullLogger<RefreshTokenCommandHandler>.Instance);

        var result = await handler.Handle(
            new RefreshTokenCommand("active-refresh-token"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("User Not Found", result.Errors);
    }

    private static UserDto CreateUser(bool isApproved = true, bool isActive = true) => new()
    {
        Id = "user-id",
        FullName = "Sample User",
        Email = "sample@example.test",
        SecurityStamp = "security-stamp",
        IsApproved = isApproved,
        IsActive = isActive
    };

    private sealed class TestTokenService(int accessTokenLifetimeSeconds) : ITokenService
    {
        public int AccessTokenLifetimeSeconds => accessTokenLifetimeSeconds;

        public string GenerateAccessToken(
            string userId,
            string name,
            string email,
            IEnumerable<string> roles,
            string securityStamp) =>
            "access-token";

        public string GenerateRefreshToken() => "new-refresh-token";

        public string HashRefreshToken(string refreshToken) => $"hash:{refreshToken}";
    }

    private sealed class TestIdentityService(
        UserDto user,
        LoginFailureReason? failureReason = null) : IIdentityService
    {
        public Task<UserAuthenticationResult> AuthenticateAsync(string email, string password) =>
            Task.FromResult(failureReason is { } reason
                ? UserAuthenticationResult.Rejected(reason)
                : user.IsActive
                    ? user.IsApproved
                        ? UserAuthenticationResult.Authenticated(user)
                        : UserAuthenticationResult.Rejected(LoginFailureReason.AccountPendingApproval)
                    : UserAuthenticationResult.Rejected(LoginFailureReason.AccountDeactivated));

        public Task<UserDto?> GetUserByIdAsync(string userId) =>
            Task.FromResult<UserDto?>(user);

        public Task<bool> EmailExistsAsync(string email) => throw new NotSupportedException();

        public Task<bool> CheckPasswordAsync(string userId, string password) =>
            throw new NotSupportedException();

        public Task<(UserDto? User, List<string> Errors)> CreateUserAsync(
            string fullName,
            string email,
            string password,
            string initials) =>
            throw new NotSupportedException();

        public Task<List<UserDto>> GetAllUsersAsync() => throw new NotSupportedException();

        public Task<(UserDto? User, List<string> Errors)> SetUserRoleAsync(
            string actorUserId,
            string targetUserId,
            string role) =>
            throw new NotSupportedException();
        public Task<(UserDto? User, List<string> Errors)> DeactivateUserAsync(
            string actorUserId,
            string targetUserId) =>
            throw new NotSupportedException();
        public Task<(UserDto? User, List<string> Errors)> ReactivateUserAsync(
            string actorUserId,
            string targetUserId) =>
            throw new NotSupportedException();
    }

    private sealed class TestContextRepository(RefreshToken? refreshToken = null) : IContextRepository
    {
        public Task<RefreshToken> AddAsync(
            RefreshToken token,
            CancellationToken cancellationToken) =>
            Task.FromResult(token);

        public Task<RefreshToken?> GetRefreshTokenByHashAsync(
            string tokenHash,
            CancellationToken cancellationToken) =>
            Task.FromResult(refreshToken?.TokenHash == tokenHash ? refreshToken : null);

        public Task<bool> RotateRefreshTokenAsync(
            RefreshToken currentToken,
            RefreshToken newToken,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<bool> SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task UpdateAsync(RefreshToken token, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
