using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;

namespace Frappe.Hosting.Defaults;

/// <summary>Runs a host from its start to its end.</summary>
public static partial class HostRunExtensions
{
    /// <summary>
    /// Runs the host until it is told to stop. When that comes before it has started, as it can while a dependency does
    /// not answer, it ends as any other stop: left alone, the start that was given up ends the process as a crash does.
    /// A background service that breaks while the host starts tells it to stop too, and then only the log says why.
    /// </summary>
    public static async Task RunUntilStoppedAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var logger = app.Logger;
        var lifetime = app.Lifetime;
        try
        {
            await app.RunAsync();
        }
        catch (Exception exception)
            when (lifetime.ApplicationStopping.IsCancellationRequested
                && !lifetime.ApplicationStarted.IsCancellationRequested
                && IsCancelled(exception)
            )
        {
            Log.StoppedBeforeItStarted(logger);
        }
    }

    /// <summary>Clients wrap a cancellation in errors of their own, and the database puts its answer inside it.</summary>
    private static bool IsCancelled(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is OperationCanceledException)
                return true;
        }

        return false;
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "The host was told to stop before it had started.")]
        public static partial void StoppedBeforeItStarted(ILogger logger);
    }
}
