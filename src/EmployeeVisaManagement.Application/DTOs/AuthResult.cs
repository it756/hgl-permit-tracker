using System.Dynamic;

namespace EmployeeVisaManagement.Application.DTOs;

public class AuthResult
{
    public string AccessToken { get; init; } = string.Empty;
    public string? RefreshToken { get; init; } = string.Empty;
    public int ExpiresIn { get; init; }
    public UserDto User { get; init; } = null!;
}
