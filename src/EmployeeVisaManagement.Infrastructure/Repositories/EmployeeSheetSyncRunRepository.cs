using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public sealed class EmployeeSheetSyncRunRepository(ApplicationDbContext context)
    : IEmployeeSheetSyncRunRepository
{
    public async Task AddAndSaveAsync(EmployeeSheetSyncRun run, CancellationToken cancellationToken)
    {
        await context.EmployeeSheetSyncRuns.AddAsync(run, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEmployeeSheetSyncRunTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken) =>
        new EmployeeSheetSyncRunTransaction(
            await context.Database.BeginTransactionAsync(cancellationToken));

    public async Task SaveChangesAsync(CancellationToken cancellationToken) =>
        await context.SaveChangesAsync(cancellationToken);

    public async Task RecordFailureAsync(EmployeeSheetSyncRun run, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        context.Attach(run);
        context.Entry(run).State = EntityState.Modified;
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<List<EmployeeSheetSyncRun>> GetLatestAsync(int count, CancellationToken cancellationToken) =>
        context.EmployeeSheetSyncRuns.AsNoTracking()
            .OrderByDescending(run => run.StartedAt)
            .Take(count)
            .ToListAsync(cancellationToken);
}

internal sealed class EmployeeSheetSyncRunTransaction(IDbContextTransaction transaction)
    : IEmployeeSheetSyncRunTransaction
{
    public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}
