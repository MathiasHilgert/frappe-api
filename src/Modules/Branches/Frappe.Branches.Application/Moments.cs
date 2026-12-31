namespace Frappe.Branches.Application;

internal static class Moments
{
    /// <summary>
    /// Now, as the database keeps it: to the microsecond. What is told to other modules is then what is kept, and two instants
    /// that are compared are compared as they are.
    /// </summary>
    public static DateTimeOffset GetKeptNow(this TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    /// <summary>The whole second an instant is in, which is what people read.</summary>
    public static DateTimeOffset StartOfSecond(this DateTimeOffset instant) =>
        instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerSecond));
}
