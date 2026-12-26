using System.Collections.Concurrent;
using Frappe.Platform.Messaging.Nats.Internal;

namespace Frappe.Platform.Testing;

/// <summary>Makes the runtime fail or wait at an armed point.</summary>
internal sealed class RuntimeFaults : IRuntimeFaults
{
    private readonly ConcurrentDictionary<(FaultPoint Point, string Tenant), int> _armed = new();
    private readonly ConcurrentDictionary<(FaultPoint Point, string Tenant), int> _fired = new();

    private readonly ConcurrentDictionary<(FaultPoint Point, string Tenant), int> _arrived = new();

    private readonly ConcurrentDictionary<(FaultPoint Point, string Tenant), TaskCompletionSource> _held = new();
    private readonly ConcurrentDictionary<(FaultPoint Point, string Tenant), TaskCompletionSource> _reached = new();

    public void Arm(FaultPoint point, string tenant, int times) => _armed[(point, tenant)] = times;

    /// <summary>Makes the runtime wait at a point until <see cref="Release"/>, or until it is told to give up.</summary>
    public void Hold(FaultPoint point, string tenant)
    {
        _held[(point, tenant)] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _reached[(point, tenant)] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Release(FaultPoint point, string tenant)
    {
        if (_held.TryRemove((point, tenant), out var gate))
            gate.TrySetResult();
    }

    /// <summary>Completes once the runtime is waiting at a held point.</summary>
    public Task Reached(FaultPoint point, string tenant) => _reached[(point, tenant)].Task;

    public int Fired(FaultPoint point, string tenant) => _fired.GetValueOrDefault((point, tenant));

    /// <summary>How many times the runtime came to a point, whatever happened to it there.</summary>
    public int Arrived(FaultPoint point, string tenant) => _arrived.GetValueOrDefault((point, tenant));

    public async ValueTask AtAsync(
        FaultPoint point,
        string tenantId,
        string messageId,
        CancellationToken cancellationToken
    )
    {
        var key = (point, tenantId);
        _arrived.AddOrUpdate(key, 1, (_, arrived) => arrived + 1);
        if (_held.TryGetValue(key, out var gate))
        {
            _reached[key].TrySetResult();
            await gate.Task.WaitAsync(cancellationToken);
        }

        while (_armed.TryGetValue(key, out var left) && left > 0)
        {
            if (!_armed.TryUpdate(key, left - 1, left))
                continue;

            _fired.AddOrUpdate(key, 1, (_, fired) => fired + 1);
            throw new SimulatedCrashException($"Simulated crash at {point} on message {messageId}.");
        }
    }
}
