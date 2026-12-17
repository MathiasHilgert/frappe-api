using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Scheduling.Quartz;

/// <summary>How the clock reaches its job store.</summary>
public sealed class SchedulerOptions
{
    public const string Section = "Scheduler";

    /// <summary>
    /// A direct connection to PostgreSQL as the runtime role. It never goes through a transaction-mode PgBouncer.
    /// </summary>
    [Required(ErrorMessage = "Scheduler:ConnectionString is required: a direct connection, not one through PgBouncer.")]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>How often a node says it is alive.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan CheckinInterval { get; set; } = TimeSpan.FromSeconds(7.5);

    /// <summary>How late a node may be before another one recovers the tick it was running.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan CheckinTolerance { get; set; } = TimeSpan.FromSeconds(7.5);
}
