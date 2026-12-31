namespace Frappe.Platform.Primitives;

/// <summary>
/// The clock of the system, which says an instant as the database keeps it: to the microsecond. What is told to other modules is then what
/// is kept, and whoever compares the two finds the same.
/// </summary>
public sealed class KeptTime : TimeProvider
{
    private KeptTime() { }

    public static TimeProvider Instance { get; } = new KeptTime();

    public override DateTimeOffset GetUtcNow()
    {
        var now = System.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
