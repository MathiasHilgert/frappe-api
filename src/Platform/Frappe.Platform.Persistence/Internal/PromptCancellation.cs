using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Lets whoever cancels database work go on at once, whatever the server does. The driver asks the server to cancel
/// through a second connection, on the thread that cancels, and a server that is frozen takes that connection and never
/// answers: each command holds up the stop of the host for as long as a connection may take, one after another. And
/// what waits for the answer to its <c>BEGIN</c> is not cancelled at all until its own time ends.
/// </summary>
internal static class PromptCancellation
{
    /// <summary>
    /// How long a server is waited for once the work is cancelled, so the caller knows how it ended. One that is well
    /// answers in milliseconds.
    /// </summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    /// <inheritdoc cref="RunAsync{T}(Func{CancellationToken, ValueTask{T}}, TimeProvider, CancellationToken)"/>
    public static Task RunAsync(
        Func<CancellationToken, ValueTask> work,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        RunAsync(
            async token =>
            {
                await work(token);
                return true;
            },
            time,
            cancellationToken
        );

    /// <summary>
    /// Runs the work. Once it is cancelled the server has <see cref="Patience"/> to say how it ended, and then it
    /// is left alone: it ends by itself, and what it did is not known, as when the connection is lost.
    /// </summary>
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "Work that is left alone still holds its token. The source has no timer and no handle to free."
    )]
    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, ValueTask<T>> work,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        CancellationTokenSource detached = new();
        var running = work(detached.Token).AsTask();
        try
        {
            return await running.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Never on this thread, which is the one that stops the host: the driver would hold it up.
            _ = detached.CancelAsync();
        }

        try
        {
            return await running.WaitAsync(Patience, time, CancellationToken.None);
        }
        catch (TimeoutException)
        {
            // It ended just then, or that was its own failure.
            if (running.IsCompleted)
                return await running;

            // Nobody waits for it any more, so nobody else would look at how it failed.
            _ = running.ContinueWith(
                static left => _ = left.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
            throw new OperationCanceledException(cancellationToken);
        }
    }
}
