using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IEmployeeSheetSyncRunTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

public interface IEmployeeSheetSyncRunRepository
{
    Task AddAndSaveAsync(EmployeeSheetSyncRun run, CancellationToken cancellationToken);
    Task<IEmployeeSheetSyncRunTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task RecordFailureAsync(EmployeeSheetSyncRun run, CancellationToken cancellationToken);
    Task<List<EmployeeSheetSyncRun>> GetLatestAsync(int count, CancellationToken cancellationToken);
}
