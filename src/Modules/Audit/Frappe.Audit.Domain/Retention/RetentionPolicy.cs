namespace Frappe.Audit.Domain.Retention;

/// <summary>How long each kind is kept. A period is over when its last moment is.</summary>
internal sealed record RetentionPolicy(TimeSpan Activity, TimeSpan Access, TimeSpan Address, TimeSpan Device)
{
    /// <summary>What is before this is over.</summary>
    public DateTimeOffset KeptSince(KeptKind kind, DateTimeOffset now) => now - Of(kind);

    public bool IsOver(KeptPeriod period, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(period);
        return new DateTimeOffset(period.Ends, TimeOnly.MinValue, TimeSpan.Zero) <= KeptSince(period.Kind, now);
    }

    private TimeSpan Of(KeptKind kind) =>
        kind switch
        {
            KeptKind.Activity => Activity,
            KeptKind.Access => Access,
            KeptKind.Address => Address,
            KeptKind.Device => Device,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Nothing says how long it is kept."),
        };
}
