using Frappe.Audit.Domain.Retention.Events;
using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Retention;

/// <summary>
/// That a period of the audit ends because it is over. It is written down before the period goes, and settled once it is
/// gone: whoever finds a period missing can tell one that ended from one that somebody took.
/// </summary>
internal sealed class Purge : AggregateRoot<PurgeId>
{
    private Purge(PurgeId id, KeptKind kind, DateOnly starts, long entries, DateTimeOffset plannedAt)
        : base(id)
    {
        Kind = kind;
        Starts = starts;
        Entries = entries;
        PlannedAt = plannedAt;
    }

    public KeptKind Kind { get; private set; }

    /// <summary>The first day of the period.</summary>
    public DateOnly Starts { get; private set; }

    /// <summary>How many it held: entries, or addresses and devices of them.</summary>
    public long Entries { get; private set; }

    public DateTimeOffset PlannedAt { get; private set; }

    /// <summary>When it was gone; none while it is not.</summary>
    public DateTimeOffset? PurgedAt { get; private set; }

    public KeptPeriod Period => new(Kind, Starts);

    public static Purge Plan(KeptPeriod period, long entries, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(period);
        return new(PurgeId.New(), period.Kind, period.Starts, entries, now);
    }

    /// <summary>Says that it is gone. Said again, it changes nothing.</summary>
    public void Settle(DateTimeOffset now)
    {
        if (PurgedAt is not null)
            return;

        PurgedAt = now;
        Raise(new PeriodPurged(Kind, Starts, Entries, now));
    }
}
