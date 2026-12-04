using EmployeeVisaManagement.Application.Features.Auth.Commands.RequestPasswordReset;
using EmployeeVisaManagement.Application.Features.Auth.Commands.ResetPassword;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;

namespace EmployeeVisaManagement.Tests;

public sealed class PasswordResetCommandHandlerTests
{
    [Fact]
    public async Task Request_handler_returns_generic_success_when_service_has_nothing_to_send()
    {
        var service = new TestPasswordResetService();
        var handler = new RequestPasswordResetCommandHandler(service);

        var result = await handler.Handle(
            new RequestPasswordResetCommand("unknown@example.test"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("unknown@example.test", service.RequestedEmail);
    }

    [Fact]
    public async Task Reset_handler_returns_service_failure_without_converting_it_to_success()
    {
        var expected = Result<bool>.Fail("The password reset link is invalid or has expired.");
        var service = new TestPasswordResetService(expected);
        var handler = new ResetPasswordCommandHandler(service);

        var result = await handler.Handle(
            new ResetPasswordCommand("employee@example.test", "invalid-token", "New-Password1"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected.Errors, result.Errors);
        Assert.Equal(("employee@example.test", "invalid-token", "New-Password1"), service.ResetRequest);
    }

    private sealed class TestPasswordResetService(Result<bool>? resetResult = null) : IPasswordResetService
    {
        public string? RequestedEmail { get; private set; }
        public (string Email, string Token, string NewPassword)? ResetRequest { get; private set; }

        public Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken)
        {
            RequestedEmail = email;
            return Task.CompletedTask;
        }

        public Task<Result<bool>> ResetPasswordAsync(
            string email,
            string token,
            string newPassword,
            CancellationToken cancellationToken)
        {
            ResetRequest = (email, token, newPassword);
            return Task.FromResult(resetResult ?? Result<bool>.Success(true));
        }
    }
}
