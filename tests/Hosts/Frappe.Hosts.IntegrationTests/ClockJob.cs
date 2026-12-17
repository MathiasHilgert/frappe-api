using System.Collections.Concurrent;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>Fires every second and writes down which tick it was.</summary>
[Schedule("* * * * * ?"), Global]
internal sealed class ClockJob : IJob
{
    public const string Name = "platform.clock";

    public static ConcurrentQueue<DateTimeOffset> Ticks { get; } = new();

    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        Ticks.Enqueue(context.ScheduledAt);
        return ValueTask.FromResult(Result.Success);
    }
}
