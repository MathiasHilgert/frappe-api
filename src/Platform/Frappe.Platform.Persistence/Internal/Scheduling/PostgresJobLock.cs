using Frappe.Platform.Scheduling;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Scheduling;

/// <summary>
/// An advisory lock held by an open transaction: it ends with the run, and with the process if that dies first.
/// </summary>
internal sealed class PostgresJobLock(NpgsqlDataSource dataSource) : IJobLock
{
    public async ValueTask<IAsyncDisposable?> TryAcquireAsync(string job, CancellationToken cancellationToken)
    {
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using var command = new NpgsqlCommand(
                "SELECT pg_try_advisory_xact_lock(hashtextextended($1, 0))",
                connection,
                transaction
            );
            command.Parameters.Add(new NpgsqlParameter { Value = $"frappe.job.{job}" });
            if (await command.ExecuteScalarAsync(cancellationToken) is true)
                return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        await connection.DisposeAsync();
        return null;
    }
}
