using System.Diagnostics;
using Frappe.Platform.Persistence.Internal;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Platform.Persistence.Tests;

public sealed class PromptCancellationTests
{
    private readonly FakeTimeProvider _time = new();

    [Test]
    public async Task WorkThatEnds_GivesItsResult()
    {
        var result = await PromptCancellation.RunAsync(_ => ValueTask.FromResult(7), _time, CancellationToken.None);

        await Assert.That(result).IsEqualTo(7);
    }

    [Test]
    public async Task WorkThatFails_FailsAsItDid()
    {
        TaskCompletionSource<int> work = new();
        work.SetException(new InvalidOperationException("no such table"));

        await Assert
            .That(() => PromptCancellation.RunAsync(_ => new ValueTask<int>(work.Task), _time, CancellationToken.None))
            .Throws<InvalidOperationException>()
            .WithMessage("no such table", StringComparison.Ordinal);
    }

    /// <summary>What the server did is not lost because somebody cancelled meanwhile: a claim it took is given back.</summary>
    [Test]
    public async Task CancelledWork_ThatEndsAllTheSame_GivesItsResult()
    {
        using CancellationTokenSource stop = new();
        TaskCompletionSource<int> work = new();
        var running = PromptCancellation.RunAsync(_ => new ValueTask<int>(work.Task), _time, stop.Token);

        await stop.CancelAsync();
        work.SetResult(7);

        await Assert.That(await running).IsEqualTo(7);
    }

    [Test]
    public async Task CancelledWork_HearsOfIt()
    {
        using CancellationTokenSource stop = new();
        var running = PromptCancellation.RunAsync(
            token => new ValueTask(new TaskCompletionSource().Task.WaitAsync(token)),
            _time,
            stop.Token
        );

        await stop.CancelAsync();

        // No time passes here: it ends because the work did.
        await Assert.That(() => running.WaitAsync(TimeSpan.FromSeconds(10))).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task CancelledWork_ThatNeverEnds_IsLeftAlone_AfterAWhile()
    {
        using CancellationTokenSource stop = new();
        TaskCompletionSource<int> work = new();
        var running = PromptCancellation.RunAsync(_ => new ValueTask<int>(work.Task), _time, stop.Token);

        await stop.CancelAsync();
        await AdvanceUntilItEndsAsync(running);

        await Assert.That(() => running).Throws<OperationCanceledException>();
        await Assert.That(work.Task.IsCompleted).IsFalse();
    }

    /// <summary>It may end at the very moment nobody waits any longer, and then it ended.</summary>
    [Test]
    public async Task CancelledWork_ThatEndsAsTheWaitDoes_IsNeverATimeout()
    {
        for (var turn = 0; turn < 1_000; turn++)
        {
            using CancellationTokenSource stop = new();
            TaskCompletionSource<int> work = new();
            var running = PromptCancellation.RunAsync(_ => new ValueTask<int>(work.Task), _time, stop.Token);
            await stop.CancelAsync();

            await Task.WhenAll(Task.Run(() => work.SetResult(7)), AdvanceUntilItEndsAsync(running));

            await Assert.That(running.Exception?.InnerException is TimeoutException).IsFalse();
        }
    }

    /// <summary>As the driver does with a server that is frozen: it holds up the thread that cancels.</summary>
    [Test]
    public async Task CancellationThatBlocks_DoesNotHoldUpWhoeverCancels()
    {
        using CancellationTokenSource stop = new();
        using ManualResetEventSlim server = new();
        TaskCompletionSource<int> work = new();
        var running = PromptCancellation.RunAsync(
            token =>
            {
                token.Register(() => server.Wait(TimeSpan.FromSeconds(30), CancellationToken.None));
                return new ValueTask<int>(work.Task);
            },
            _time,
            stop.Token
        );

        await stop.CancelAsync().WaitAsync(TimeSpan.FromSeconds(10));
        await AdvanceUntilItEndsAsync(running);

        await Assert.That(() => running).Throws<OperationCanceledException>();
        server.Set();
    }

    /// <summary>The wait starts on another thread, so one step of the clock could come before it.</summary>
    private async Task AdvanceUntilItEndsAsync(Task running)
    {
        var started = Stopwatch.GetTimestamp();
        while (!running.IsCompleted && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10))
        {
            _time.Advance(PromptCancellation.Patience);
            await Task.Yield();
        }
    }
}
