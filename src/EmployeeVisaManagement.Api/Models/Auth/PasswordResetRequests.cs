using System.ComponentModel.DataAnnotations;

namespace EmployeeVisaManagement.Api.Models.Auth;

/// <summary>Request to send password-reset instructions to an approved account.</summary>
public sealed record ForgotPasswordRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public required string Email { get; init; }
}

/// <summary>Request to set a new password using a password-reset token.</summary>
public sealed record ResetPasswordRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public required string Email { get; init; }

    [Required, MaxLength(4096)]
    public required string Token { get; init; }

    [Required, MinLength(1), MaxLength(256)]
    public required string NewPassword { get; init; }

    [Required, Compare(nameof(NewPassword)), MaxLength(256)]
    public required string ConfirmPassword { get; init; }
}
