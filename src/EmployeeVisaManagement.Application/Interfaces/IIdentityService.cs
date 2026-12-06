using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IIdentityService
{
    Task<bool> EmailExistsAsync(string email);

    Task<bool> CheckPasswordAsync(
        string userId,
        string password);
    Task<(UserDto? User, List<string> Errors)> CreateUserAsync(
        string fullName,
        string email,
        string password,
        string initials);
    Task<UserAuthenticationResult> AuthenticateAsync(
        string email,
        string password);
    Task<UserDto?> GetUserByIdAsync(string userId);
    Task<List<UserDto>> GetAllUsersAsync();
    Task<(UserDto? User, List<string> Errors)> SetUserRoleAsync(
        string actorUserId,
        string targetUserId,
        string role);
    Task<(UserDto? User, List<string> Errors)> DeactivateUserAsync(
        string actorUserId,
        string targetUserId);
    Task<(UserDto? User, List<string> Errors)> ReactivateUserAsync(
        string actorUserId,
        string targetUserId);
}
