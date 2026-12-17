namespace Frappe.Platform.Scheduling;

/// <summary>A job a platform capability provides itself. It belongs to no module, so it is always global.</summary>
/// <param name="Type">The job.</param>
public sealed record PlatformJob(Type Type);
