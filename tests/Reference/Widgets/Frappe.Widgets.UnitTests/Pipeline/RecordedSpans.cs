using System.Collections.Concurrent;
using System.Diagnostics;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>The spans of the pipeline that continue one trace, however many other tests run beside this one.</summary>
internal sealed class RecordedSpans : IDisposable
{
    private readonly ActivityTraceId _trace = ActivityTraceId.CreateRandom();
    private readonly ActivityListener _listener;
    private readonly ConcurrentQueue<Activity> _spans = new();

    public RecordedSpans()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => string.Equals(source.Name, "Frappe.Platform.Triggers", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> options) =>
                options.TraceId == _trace ? ActivitySamplingResult.AllData : ActivitySamplingResult.None,
            ActivityStopped = span =>
            {
                if (span.TraceId == _trace)
                    _spans.Enqueue(span);
            },
        };
        ActivitySource.AddActivityListener(_listener);
        TraceParent = $"00-{_trace}-{ActivitySpanId.CreateRandom()}-01";
    }

    /// <summary>What a message carries to continue the trace.</summary>
    public string TraceParent { get; }

    public IReadOnlyList<Activity> Spans => [.. _spans];

    public void Dispose() => _listener.Dispose();
}
