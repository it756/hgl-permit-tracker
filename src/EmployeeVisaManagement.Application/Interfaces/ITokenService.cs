namespace EmployeeVisaManagement.Application.Interfaces;

public interface ITokenService
{
    int AccessTokenLifetimeSeconds { get; }

    string GenerateAccessToken(
        string userId,
        string name,
        string email,
        IEnumerable<string> roles,
        string securityStamp);

    string GenerateRefreshToken();
    string HashRefreshToken(string refreshToken);
}
