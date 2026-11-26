using EmployeeVisaManagement.Application.Interfaces;
using Npgsql;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class EmployeeSheetSyncCheckLock(string connectionString) : IEmployeeSheetSyncCheckLock
{
    private const long LockId = 7_301_920_261_125_000;

    public async Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(
                "SELECT pg_advisory_lock(@lock_id)", connection);
            command.Parameters.AddWithValue("lock_id", LockId);
            await command.ExecuteScalarAsync(cancellationToken);
            return new Releaser(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class Releaser(NpgsqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand(
                    "SELECT pg_advisory_unlock(@lock_id)", connection);
                command.Parameters.AddWithValue("lock_id", LockId);
                await command.ExecuteScalarAsync();
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }

    }
}
