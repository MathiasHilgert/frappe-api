using System.Collections.Concurrent;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Stops a request of one tenant in the middle of its handler, or makes it throw there.</summary>
internal sealed class WidgetGate
{
    private readonly ConcurrentDictionary<TenantId, TaskCompletionSource> _pending = new();
    private readonly ConcurrentDictionary<TenantId, TaskCompletionSource> _gates = new();
    private readonly ConcurrentDictionary<TenantId, TaskCompletionSource> _reached = new();
    private readonly ConcurrentDictionary<TenantId, int> _failures = new();

    /// <summary>The next request of the tenant waits in its handler until <see cref="Release"/>.</summary>
    public void HoldNext(TenantId tenant)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _reached[tenant] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gates[tenant] = gate;
        _pending[tenant] = gate;
    }

    /// <summary>Completes once the held request is waiting.</summary>
    public Task Reached(TenantId tenant) => _reached[tenant].Task;

    public void Release(TenantId tenant) => _gates[tenant].TrySetResult();

    /// <summary>The next requests of the tenant throw in their handler.</summary>
    public void FailNext(TenantId tenant, int times = 1) => _failures[tenant] = times;

    public async Task PassAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        while (_failures.TryGetValue(tenant, out var left) && left > 0)
        {
            if (_failures.TryUpdate(tenant, left - 1, left))
                throw new InvalidOperationException("The handler broke.");
        }

        // Only the first request to arrive is held; the ones that follow pass.
        if (_pending.TryRemove(tenant, out var gate))
        {
            _reached[tenant].TrySetResult();
            await gate.Task.WaitAsync(cancellationToken);
        }
    }
}
