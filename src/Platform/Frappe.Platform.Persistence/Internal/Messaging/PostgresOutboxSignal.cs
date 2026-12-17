using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Messaging;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Hears <c>NOTIFY</c> on a dedicated session connection (<c>ConnectionStrings:Relay</c>), which a transaction-mode
/// pooler cannot carry. Without that connection string, or while the connection is down, the relay just polls.
/// </summary>
internal sealed partial class PostgresOutboxSignal(
    string? connectionString,
    TimeProvider time,
    ILogger<PostgresOutboxSignal> logger
) : IOutboxSignal, IAsyncDisposable
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _gate = new();
    private TaskCompletionSource _written = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _listener;

    public async ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        Task written;
        lock (_gate)
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
                _listener ??= ListenAsync(_stop.Token);

            written = _written.Task;
        }

        using var elapsed = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var completed = await Task.WhenAny(written, Task.Delay(timeout, time, elapsed.Token));
        await elapsed.CancelAsync();
        if (completed != written)
            cancellationToken.ThrowIfCancellationRequested();
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_listener is not null)
            await _listener.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        _stop.Dispose();
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The listener is an optimisation: whatever breaks it, the relay keeps polling and the listener reconnects."
    )]
    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        await Task.Yield();
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                connection.Notification += (_, _) => Pulse();
                await using (var listen = new NpgsqlCommand($"LISTEN {MessagingTables.Channel}", connection))
                    await listen.ExecuteNonQueryAsync(cancellationToken);

                // Whatever was written while the listener was away is picked up by one early poll.
                Pulse();
                while (true)
                    await connection.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Log.ListenerFailed(logger, exception);
                await Task.Delay(ReconnectDelay, time, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private void Pulse()
    {
        TaskCompletionSource written;
        lock (_gate)
        {
            written = _written;
            _written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        written.TrySetResult();
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "The outbox listener lost its connection; the relay polls until it is back."
        )]
        public static partial void ListenerFailed(ILogger logger, Exception exception);
    }
}
