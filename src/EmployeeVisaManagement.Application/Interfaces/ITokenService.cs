namespace EmployeeVisaManagement.Application.Interfaces;

public interface ITokenService
{
    string GenerateAccessToken(
        string userId,
        string name,
        string email,
        IEnumerable<string> roles,
        string securityStamp);

    string GenerateRefreshToken();
    string HashRefreshToken(string refreshToken);
}
