namespace Frappe.Branches.Application;

internal static class Moments
{
    /// <summary>The whole second an instant is in, which is what people read.</summary>
    public static DateTimeOffset StartOfSecond(this DateTimeOffset instant) =>
        instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerSecond));
}
