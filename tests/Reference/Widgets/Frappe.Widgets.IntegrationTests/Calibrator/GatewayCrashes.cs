using System.Collections.Concurrent;

namespace Frappe.Widgets.IntegrationTests.Calibrator;

/// <summary>Kills the work on one widget right after the provider answered and before anything is committed.</summary>
internal sealed class GatewayCrashes
{
    private readonly ConcurrentDictionary<Guid, int> _left = new();
    private readonly ConcurrentDictionary<Guid, int> _fired = new();

    public void CrashNext(Guid widget, int times) => _left[widget] = times;

    public int Fired(Guid widget) => _fired.GetValueOrDefault(widget);

    public void AfterAnswer(Guid widget)
    {
        while (_left.TryGetValue(widget, out var left) && left > 0)
        {
            if (!_left.TryUpdate(widget, left - 1, left))
                continue;

            _fired.AddOrUpdate(widget, 1, (_, fired) => fired + 1);
            throw new SimulatedCrashException($"Simulated crash after the provider answered about {widget}.");
        }
    }
}
