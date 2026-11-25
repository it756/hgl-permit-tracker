using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Shared;
using Microsoft.AspNetCore.Identity;

namespace EmployeeVisaManagement.Infrastructure.Identity.Services;

public sealed class IdentityService(
    UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager) : IIdentityService
{
    public async Task<bool> EmailExistsAsync(string email)
    {
        return await userManager.FindByEmailAsync(email) is not null;
    }

    public async Task<(UserDto? User, List<string> Errors)> CreateUserAsync(
        string fullName,
        string email,
        string password,
        string initials)
    {

        var user = new ApplicationUser
        {
            FullName = fullName,
            UserName = email,
            Email = email,
            Initials = initials,
            EnableNotifications = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            var errors = result.Errors
                .Select(error => error.Description)
                .ToList();

            return (null, errors);
        }
    var userDto = new UserDto
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email!,
        Initials = user.Initials,
        EnableNotifications = user.EnableNotifications,
        CreatedAt = user.CreatedAt,
        LastUpdatedAt = user.LastUpdatedAt
    };
    return (userDto, new List<string>());
    }

    public async Task<bool> CheckPasswordAsync(
        string userId,
        string password)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user is null)
            return false;

        return await userManager.CheckPasswordAsync(user, password);
    }

    public async Task<UserDto?> AuthenticateAsync(string email,string password)
    {

        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
            return null;

        var result = await signInManager.CheckPasswordSignInAsync(
            user,
            password,
            lockoutOnFailure: true);

        if (!result.Succeeded)
            return null;

        return new UserDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email!,
            Initials = user.Initials,
            EnableNotifications = user.EnableNotifications,
            CreatedAt = user.CreatedAt,
            LastUpdatedAt = user.LastUpdatedAt
        };
    }


    public async Task<UserDto?> GetUserByIdAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user is null)
            return null;

        return new UserDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email!,
            Initials = user.Initials,
            EnableNotifications = user.EnableNotifications,
            CreatedAt = user.CreatedAt,
            LastUpdatedAt = user.LastUpdatedAt
        };
    }

}