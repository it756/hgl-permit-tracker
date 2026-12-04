using EmployeeVisaManagement.Shared;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IPasswordResetService
{
    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken);

    Task<Result<bool>> ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken);
}
