using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Retention;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Retention.KeepPeriods;

/// <summary>
/// A period ends in two runs. The first writes down that it is over; the next, once that is committed, ends it and says so.
/// Whatever stops half way, what is written down is ended by the run after, and nothing goes that nobody wrote down.
/// </summary>
internal sealed class KeepPeriodsHandler(
    IAuditPeriods periods,
    IPurgeRepository purges,
    RetentionPolicy policy,
    IAfterCommit afterCommit
) : ICommandHandler<KeepPeriods, Result>
{
    /// <summary>How many months ahead there is room for. The run of any day of them is in time to make more.</summary>
    private const int MonthsAhead = 3;

    /// <summary>A period written down for longer than this and still there is late.</summary>
    private static readonly TimeSpan InTime = TimeSpan.FromDays(1);

    public async ValueTask<Result> Handle(KeepPeriods command, CancellationToken cancellationToken)
    {
        // Whoever writes waits a little each time the audit is asked for, so with somebody who does not let go it is asked
        // for once in a run and no more.
        var isFree = await periods.PrepareAsync(MonthsAhead, cancellationToken);
        var held = await periods.ListAsync(cancellationToken);
        var there = held.Select(PeriodOf).ToHashSet();
        var open = await purges.ListOpenAsync(cancellationToken);
        // It went, and what ended it stopped before saying so. It is said whatever is kept from now on.
        foreach (var purge in open.Where(purge => !there.Contains(purge.Period)))
            purge.Settle(command.AsOf);

        // One whose setting was changed after it was written down is not over any more: it stays, and so does its time to go.
        // Where something was done from goes before its entry, the only one that says whose it is.
        var due = open.Where(purge => there.Contains(purge.Period) && policy.IsOver(purge.Period, command.AsOf))
            .OrderBy(purge => purge.Kind is KeptKind.Activity or KeptKind.Access)
            .ToList();
        foreach (var purge in due)
        {
            isFree = isFree && await periods.DropAsync(BranchOf(purge.Kind), purge.Starts, cancellationToken);
            if (!isFree)
                break;

            purge.Settle(command.AsOf);
        }

        there.ExceptWith(open.Select(purge => purge.Period));
        foreach (var period in there.Where(period => policy.IsOver(period, command.AsOf)))
        {
            var entries = await periods.CountAsync(BranchOf(period.Kind), period.Starts, cancellationToken);
            purges.Add(Purge.Plan(period, entries, command.AsOf));
        }

        foreach (var kind in Enum.GetValues<KeptKind>())
            await MeasureAsync(kind, command.AsOf, cancellationToken);

        // A month from now has to be there today: with less than that, somebody still has time to look at it.
        var nextMonth = DateOnly.FromDateTime(command.AsOf.UtcDateTime).AddMonths(1);
        var room = held.Where(period => period.HasRoom).Select(PeriodOf).ToList();
        var isShort = Enum.GetValues<KeptKind>()
            .Any(kind => !room.Exists(period => period.Kind == kind && period.Holds(nextMonth)));
        var isLate = due.Exists(purge => purge.PurgedAt is null && command.AsOf - purge.PlannedAt > InTime);
        afterCommit.Run(() => AuditTelemetry.Kept(isShort, isLate));
        return Result.Success;
    }

    private static KeptPeriod PeriodOf(AuditPeriod period) => new((KeptKind)(int)period.Branch, period.Starts);

    private static AuditBranch BranchOf(KeptKind kind) => (AuditBranch)(int)kind;

    private async Task MeasureAsync(KeptKind kind, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var bytes = await periods.SizeAsync(BranchOf(kind), cancellationToken);
        var oldest = await periods.OldestAsync(BranchOf(kind), cancellationToken);
        afterCommit.Run(() => AuditTelemetry.Stored(kind, bytes, oldest is { } at ? asOf - at : TimeSpan.Zero));
    }
}
