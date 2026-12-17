using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Frappe.Platform.Testing;

/// <summary>
/// What one instrument measured while this lives. Instruments belong to the whole process, so by default only the
/// measurements caused by the test that created the recorder count, however many other tests run beside it.
/// </summary>
public sealed class MetricRecorder : IDisposable
{
    private static readonly AsyncLocal<MetricRecorder?> Current = new();

    private readonly ConcurrentQueue<MetricMeasurement> _measurements = new();
    private readonly MeterListener _listener = new();
    private readonly bool _everywhere;

    /// <summary>Starts recording one instrument.</summary>
    /// <param name="instrument">The instrument's name.</param>
    /// <param name="everywhere">Also counts what background work measured, such as a gauge.</param>
    public MetricRecorder(string instrument, bool everywhere = false)
    {
        _everywhere = everywhere;
        Current.Value = this;
        _listener.InstrumentPublished = (published, listener) =>
        {
            if (string.Equals(published.Name, instrument, StringComparison.Ordinal))
                listener.EnableMeasurementEvents(published);
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) => Record(value, tags));
        _listener.SetMeasurementEventCallback<double>((_, value, tags, _) => Record(value, tags));
        _listener.Start();
    }

    public IReadOnlyList<MetricMeasurement> Measurements => [.. _measurements];

    public void Dispose() => _listener.Dispose();

    private void Record(double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        if (!_everywhere && !ReferenceEquals(Current.Value, this))
            return;

        Dictionary<string, string> labels = new(StringComparer.Ordinal);
        foreach (var (name, label) in tags)
            labels[name] = label?.ToString() ?? string.Empty;

        _measurements.Enqueue(new(value, labels));
    }
}
