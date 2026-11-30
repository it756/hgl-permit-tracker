using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public class ContextRepository : IContextRepository
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<ContextRepository> _logger;

    public ContextRepository(ApplicationDbContext context, ILogger<ContextRepository> logger)
    {
        _context = context;
        _logger = logger;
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

    // public async Task<RefreshToken> AddAsync(
    // RefreshToken refreshToken,
    // CancellationToken cancellationToken)
    // {
    //     await using var transaction =
    //         await _context.Database.BeginTransactionAsync(cancellationToken);

    //     // Serialize logins for the same user before revoking and replacing sessions.
    //     await _context.Database
    //         .SqlQuery<string>($"""
    //             SELECT "Id" AS "Value"
    //             FROM identity."AspNetUsers"
    //             WHERE "Id" = {refreshToken.UserId}
    //             FOR UPDATE
    //             """)
    //         .SingleAsync(cancellationToken);

    //     var now = DateTimeOffset.UtcNow;

    //     await _context.RefreshToken
    //         .Where(x => x.UserId == refreshToken.UserId && x.RevokedAt == null)
    //         .ExecuteUpdateAsync(setters => setters
    //             .SetProperty(x => x.RevokedAt, now)
    //             .SetProperty(x => x.UpdatedAt, (DateTimeOffset?)now),
    //             cancellationToken);

    //     var historyCutoff = now.AddDays(-30);

    //     await _context.RefreshToken
    //         .Where(x =>
    //             x.RevokedAt < historyCutoff ||
    //             x.ExpiresAt < historyCutoff)
    //         .ExecuteDeleteAsync(cancellationToken);

    //     await _context.RefreshToken.AddAsync(refreshToken, cancellationToken);
    //     await _context.SaveChangesAsync(cancellationToken);
    //     await transaction.CommitAsync(cancellationToken);

    //     return refreshToken;
    // }

    public async Task<RefreshToken> AddAsync(
    RefreshToken refreshToken,
    CancellationToken cancellationToken)
    {
        var totalTimer = Stopwatch.StartNew();
        var stageTimer = Stopwatch.StartNew();

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Persistence.StageCompleted {Stage} {DurationMs}",
            "BeginTransaction",
            stageTimer.Elapsed.TotalMilliseconds);

        // Serialize logins for the same user.
        stageTimer.Restart();

        await _context.Database
            .SqlQuery<string>($"""
                SELECT "Id" AS "Value"
                FROM identity."AspNetUsers"
                WHERE "Id" = {refreshToken.UserId}
                FOR UPDATE
                """)
            .SingleAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Persistence.StageCompleted {Stage} {DurationMs}",
            "AcquireUserLock",
            stageTimer.Elapsed.TotalMilliseconds);

        var now = DateTimeOffset.UtcNow;

        stageTimer.Restart();

        await _context.RefreshToken
            .Where(x => x.UserId == refreshToken.UserId && x.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.RevokedAt, now)
                    .SetProperty(x => x.UpdatedAt, (DateTimeOffset?)now),
                cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Persistence.StageCompleted {Stage} {DurationMs}",
            "RevokeExistingTokens",
            stageTimer.Elapsed.TotalMilliseconds);

        stageTimer.Restart();

        var historyCutoff = now.AddDays(-30);

        await _context.RefreshToken
            .Where(x =>
                x.RevokedAt < historyCutoff ||
                x.ExpiresAt < historyCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Persistence.StageCompleted {Stage} {DurationMs}",
            "CleanupTokenHistory",
            stageTimer.Elapsed.TotalMilliseconds);

        stageTimer.Restart();

        await _context.RefreshToken.AddAsync(
            refreshToken,
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Persistence.StageCompleted {Stage} {DurationMs}",
            "InsertRefreshToken",
            stageTimer.Elapsed.TotalMilliseconds);

        stageTimer.Restart();

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Persistence.StageCompleted {Stage} {DurationMs}",
            "CommitTransaction",
            stageTimer.Elapsed.TotalMilliseconds);

        _logger.LogInformation(
            "RefreshToken.Persistence.Completed {UserId} {TotalDurationMs}",
            refreshToken.UserId,
            totalTimer.Elapsed.TotalMilliseconds);

        return refreshToken;
    }

    // public async Task<bool> RotateRefreshTokenAsync(
    // RefreshToken currentToken,
    // RefreshToken newToken,
    // CancellationToken cancellationToken)
    // {
    //     await using var transaction =
    //         await _context.Database.BeginTransactionAsync(cancellationToken);

    //     var now = DateTimeOffset.UtcNow;

    //     var updatedRows = await _context.RefreshToken
    //         .Where(x =>
    //             x.Id == currentToken.Id &&
    //             x.RevokedAt == null &&
    //             x.ExpiresAt > now)
    //         .ExecuteUpdateAsync(setters => setters
    //             .SetProperty(x => x.RevokedAt, now)
    //             .SetProperty(x => x.UpdatedAt, now),
    //             cancellationToken);

    //     if (updatedRows == 0)
    //         return false;

    //     await _context.RefreshToken.AddAsync(newToken, cancellationToken);

    //     await _context.SaveChangesAsync(cancellationToken);

    //     await transaction.CommitAsync(cancellationToken);

    //     return true;
    // }

public async Task<bool> RotateRefreshTokenAsync(
    RefreshToken currentToken,
    RefreshToken newToken,
    CancellationToken cancellationToken)
    {
        var totalTimer = Stopwatch.StartNew();
        var stageTimer = Stopwatch.StartNew();

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Rotation.StageCompleted {Stage} {DurationMs}",
            "BeginTransaction",
            stageTimer.Elapsed.TotalMilliseconds);

        var now = DateTimeOffset.UtcNow;

        stageTimer.Restart();

        var updatedRows = await _context.RefreshToken
            .Where(x =>
                x.Id == currentToken.Id &&
                x.RevokedAt == null &&
                x.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.RevokedAt, now)
                .SetProperty(x => x.UpdatedAt, now),
                cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Rotation.StageCompleted {Stage} {DurationMs} {UpdatedRows}",
            "RevokeCurrentToken",
            stageTimer.Elapsed.TotalMilliseconds,
            updatedRows);

        if (updatedRows == 0)
            return false;

        stageTimer.Restart();

        await _context.RefreshToken.AddAsync(
            newToken,
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Rotation.StageCompleted {Stage} {DurationMs}",
            "InsertReplacementToken",
            stageTimer.Elapsed.TotalMilliseconds);

        stageTimer.Restart();

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "RefreshToken.Rotation.StageCompleted {Stage} {DurationMs}",
            "CommitTransaction",
            stageTimer.Elapsed.TotalMilliseconds);

        _logger.LogInformation(
            "RefreshToken.Rotation.Completed {DurationMs} {Success}",
            totalTimer.Elapsed.TotalMilliseconds,
            true);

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
