namespace EmployeeVisaManagement.Application.DTOs;

public enum LoginFailureReason
{
    InvalidCredentials,
    AccountPendingApproval,
    AccountDeactivated
}

public sealed record UserAuthenticationResult(
    UserDto? User,
    LoginFailureReason? FailureReason)
{
    public static UserAuthenticationResult Authenticated(UserDto user) =>
        new(user, null);

    public static UserAuthenticationResult Rejected(LoginFailureReason reason) =>
        new(null, reason);
}
