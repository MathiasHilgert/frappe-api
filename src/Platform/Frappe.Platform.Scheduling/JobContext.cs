namespace Frappe.Platform.Scheduling;

/// <summary>One tick of a job.</summary>
/// <param name="ScheduledAt">
/// The moment the schedule named. Commands receive it instead of the current time, so a late or repeated run gives
/// the same result.
/// </param>
public sealed record JobContext(DateTimeOffset ScheduledAt);
