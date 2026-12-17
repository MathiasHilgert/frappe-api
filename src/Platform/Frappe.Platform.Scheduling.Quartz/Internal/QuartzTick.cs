using Quartz;

namespace Frappe.Platform.Scheduling.Quartz.Internal;

/// <summary>
/// The only Quartz job there is: every platform job is stored as this type with its own name, so no module type
/// name is ever written to the job store.
/// </summary>
internal sealed class QuartzTick(JobLauncher launcher) : global::Quartz.IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        // After a crash another node fires the same tick again, and this is still the moment of the original.
        var scheduledAt = context.ScheduledFireTimeUtc ?? context.FireTimeUtc;
        await launcher.RunAsync(context.JobDetail.Key.Name, scheduledAt, cancellationToken);
    }
}
