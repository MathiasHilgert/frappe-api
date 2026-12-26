using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;

namespace Frappe.Platform.Scheduling.Quartz.Internal;

/// <summary>
/// Quartz as a service of the host that ends when the host says so. Its own waits for the job store with no limit, so a
/// database that is frozen keeps the process alive until somebody kills it. A tick that is left behind is fired again
/// by another node, as after a crash.
/// </summary>
internal sealed partial class StoppableClock(QuartzHostedService quartz, ILogger<StoppableClock> logger)
    : IHostedLifecycleService
{
    public Task StartingAsync(CancellationToken cancellationToken) => quartz.StartingAsync(cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken) => quartz.StartAsync(cancellationToken);

    public Task StartedAsync(CancellationToken cancellationToken) => quartz.StartedAsync(cancellationToken);

    public Task StoppingAsync(CancellationToken cancellationToken) => quartz.StoppingAsync(cancellationToken);

    public Task StoppedAsync(CancellationToken cancellationToken) => quartz.StoppedAsync(cancellationToken);

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The host is stopping: whatever Quartz could not finish is recovered by another node, and is said."
    )]
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            // On a thread of its own: part of what it does before it first waits talks to the database too.
            await Task.Run(() => quartz.StopAsync(cancellationToken), CancellationToken.None)
                .WaitAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            Log.LeftBehind(logger, exception);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "The clock did not stop in time; another node recovers the ticks it had in hand."
        )]
        public static partial void LeftBehind(ILogger logger, Exception exception);
    }
}
