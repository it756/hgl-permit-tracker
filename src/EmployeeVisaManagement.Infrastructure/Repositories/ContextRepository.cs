using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public class ContextRepository : IContextRepository
{
    private readonly ApplicationDbContext _context;

    public ContextRepository(ApplicationDbContext context)
    {
        _context = context;
    }


    public async Task<bool> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return await _context.SaveChangesAsync(cancellationToken) > 0;
    }

     public Task<RefreshToken?> GetRefreshTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        return _context.RefreshToken
            .FirstOrDefaultAsync(
                x => x.TokenHash == tokenHash,
                cancellationToken);
    }

    public async Task<RefreshToken> AddAsync(
    RefreshToken refreshToken,
    CancellationToken cancellationToken)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        // Serialize logins for the same user before revoking and replacing sessions.
        await _context.Database
            .SqlQuery<string>($"""
                SELECT "Id" AS "Value"
                FROM identity."AspNetUsers"
                WHERE "Id" = {refreshToken.UserId}
                FOR UPDATE
                """)
            .SingleAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;

        await _context.RefreshToken
            .Where(x => x.UserId == refreshToken.UserId && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.RevokedAt, now)
                .SetProperty(x => x.UpdatedAt, (DateTimeOffset?)now),
                cancellationToken);

        var historyCutoff = now.AddDays(-30);

        await _context.RefreshToken
            .Where(x =>
                x.RevokedAt < historyCutoff ||
                x.ExpiresAt < historyCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        await _context.RefreshToken.AddAsync(refreshToken, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return refreshToken;
    }

    public async Task<bool> RotateRefreshTokenAsync(
    RefreshToken currentToken,
    RefreshToken newToken,
    CancellationToken cancellationToken)
{
    await using var transaction =
        await _context.Database.BeginTransactionAsync(cancellationToken);

    var now = DateTimeOffset.UtcNow;

    var updatedRows = await _context.RefreshToken
        .Where(x =>
            x.Id == currentToken.Id &&
            x.RevokedAt == null &&
            x.ExpiresAt > now)
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.RevokedAt, now)
            .SetProperty(x => x.UpdatedAt, now),
            cancellationToken);

    if (updatedRows == 0)
        return false;

    await _context.RefreshToken.AddAsync(newToken, cancellationToken);

    await _context.SaveChangesAsync(cancellationToken);

    await transaction.CommitAsync(cancellationToken);

    return true;
}


    public async Task UpdateAsync(
    RefreshToken refreshToken,
    CancellationToken cancellationToken)
    {
        refreshToken.UpdatedAt = DateTimeOffset.UtcNow;

        _context.RefreshToken.Update(refreshToken);

        await _context.SaveChangesAsync(cancellationToken);
    }
}
