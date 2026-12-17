using Frappe.Platform.Primitives;

namespace Frappe.Platform.Scheduling;

/// <summary>
/// A trigger that fires on a clock. Like every trigger it holds no logic: it dispatches one command. It declares
/// <see cref="ScheduleAttribute"/> and exactly one of <see cref="PerTenantAttribute"/> and
/// <see cref="GlobalAttribute"/>. A tick may run twice after a failover and a missed one is never caught up, so
/// what it dispatches is idempotent and processes a bounded batch.
/// </summary>
public interface IJob
{
    ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken);
}
