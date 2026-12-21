using System.ComponentModel.DataAnnotations;

namespace Frappe.Hosting.Defaults;

/// <summary>
/// How many requests one caller may make in one window. The limit is one for the platform, however many replicas
/// answer; while the store they share is out of reach, each replica counts on its own.
/// </summary>
public sealed class RateLimitOptions
{
    [Range(1, 1_000_000)]
    public int PermitLimit { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How many requests one caller may make in one day of the calendar, in UTC; none when it has no such budget. Only
    /// the shared store counts the day: while it is out of reach no replica does, and a store that loses its data
    /// starts the day again. What must never be passed, such as the cap of a paid provider, needs a limit of its own.
    /// </summary>
    [Range(1, 1_000_000_000)]
    public int? DailyPermitLimit { get; set; }
}
