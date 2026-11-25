namespace EmployeeVisaManagement.Application.Interfaces;

public interface ITokenService
{
    string GenerateAccessToken(
        string userId,
        string name,
        string email);

    string GenerateRefreshToken();
    string HashRefreshToken(string refreshToken);
}