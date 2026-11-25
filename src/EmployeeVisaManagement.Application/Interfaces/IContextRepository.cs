using EmployeeVisaManagement.Domain.Entities;
namespace EmployeeVisaManagement.Application.Interfaces;

public interface IContextRepository
{
    Task<bool> SaveChangesAsync(CancellationToken cancellationToken);
    Task<RefreshToken> AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken);
    Task<RefreshToken?> GetRefreshTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken);

    Task<bool> RotateRefreshTokenAsync(
    RefreshToken currentToken,
    RefreshToken newToken,
    CancellationToken cancellationToken);
    

    Task UpdateAsync(
        RefreshToken refreshToken,
        CancellationToken cancellationToken);
}