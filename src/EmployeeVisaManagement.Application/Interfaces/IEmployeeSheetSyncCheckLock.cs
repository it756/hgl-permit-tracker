namespace EmployeeVisaManagement.Application.Interfaces;

public interface IEmployeeSheetSyncCheckLock
{
    Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken);
}
