namespace Frappe.Identity.Application;

internal static class Moments
{
    /// <summary>
    /// Now, as the database keeps it: to the microsecond. What is told to other modules is then what is kept, and two
    /// of them that compare it find the same moment.
    /// </summary>
    public static DateTimeOffset GetKeptNow(this TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
