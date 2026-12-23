using System.Collections.Concurrent;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>A clock on which nothing that waits a moment goes on until it is told to.</summary>
internal sealed class StoppedClock : TimeProvider
{
    private readonly ConcurrentQueue<(TimerCallback Callback, object? State)> _waiting = new();
    private readonly ConcurrentQueue<TimeSpan> _waits = new();

    /// <summary>Done once somebody waits.</summary>
    public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyCollection<TimeSpan> Waits => _waits;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _waits.Enqueue(dueTime);
        if (dueTime < TimeSpan.FromSeconds(1))
        {
            _waiting.Enqueue((callback, state));
            Asked.TrySetResult();
        }

        return new Timer();
    }

    public void Go()
    {
        while (_waiting.TryDequeue(out var one))
            one.Callback(one.State);
    }

    private sealed class Timer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() { }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
