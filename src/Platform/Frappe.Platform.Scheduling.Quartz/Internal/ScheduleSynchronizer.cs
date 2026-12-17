using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;

namespace Frappe.Platform.Scheduling.Quartz.Internal;

/// <summary>
/// Makes the stored schedules match the code before the clock starts: the attributes are the only place where a
/// schedule is written. An unchanged trigger is left alone, so restarting a host never moves its next tick.
/// </summary>
internal sealed partial class ScheduleSynchronizer(
    ISchedulerFactory schedulers,
    JobCatalog catalog,
    ILogger<ScheduleSynchronizer> logger
) : IHostedService
{
    private const string Group = "frappe";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var invalid = catalog.Jobs.FirstOrDefault(job => !CronExpression.TryParse(job.Cron, out _));
        if (invalid is not null)
            throw new InvalidOperationException(
                $"{invalid.Type.FullName} declares the schedule '{invalid.Cron}', which is not a Quartz cron expression."
            );

        var scheduler = await schedulers.GetScheduler(cancellationToken);
        foreach (var job in catalog.Jobs)
            await ScheduleAsync(scheduler, job, cancellationToken);

        foreach (var stored in await scheduler.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(Group), cancellationToken))
        {
            if (catalog.Find(stored.Name) is not null)
                continue;

            await scheduler.DeleteJob(stored, cancellationToken);
            Log.Removed(logger, stored.Name);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task ScheduleAsync(
        IScheduler scheduler,
        JobDescriptor job,
        CancellationToken cancellationToken
    )
    {
        var key = new TriggerKey(job.Name, Group);
        if (
            await scheduler.GetTrigger(key, cancellationToken) is ICronTrigger { CronExpressionString: { } stored }
            && string.Equals(stored, job.Cron, StringComparison.Ordinal)
        )
            return;

        // A crashed tick is recovered by another node; a missed one is not: the schedule goes on from now.
        var detail = JobBuilder
            .Create<QuartzTick>()
            .WithIdentity(job.Name, Group)
            .RequestRecovery()
            .StoreDurably()
            .Build();
        var trigger = TriggerBuilder
            .Create()
            .WithIdentity(key)
            .ForJob(detail)
            .WithOverlapPolicy(OverlapPolicy.Skip)
            .WithCronSchedule(job.Cron, cron =>
                cron.InTimeZone(TimeZoneInfo.Utc).WithMisfireInstruction(CronTriggerMisfireInstruction.DoNothing)
            )
            .Build();
        await scheduler.ScheduleJob(detail, [trigger], new ScheduleJobOptions { Replace = true }, cancellationToken);
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "The job {Job} no longer exists; its schedule is removed."
        )]
        public static partial void Removed(ILogger logger, string job);
    }
}
