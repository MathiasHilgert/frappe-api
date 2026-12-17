using Frappe.Platform.Application.Abstractions;

namespace Frappe.Platform.Scheduling;

/// <summary>
/// Module-private, written by the fan-out: run this job for the tenant of the envelope. Each job closes the type,
/// so each has its own subject, consumer, retries and dead letters.
/// </summary>
/// <typeparam name="TJob">The job.</typeparam>
/// <param name="ScheduledAt">The tick.</param>
internal sealed record JobRunRequested<TJob>(DateTimeOffset ScheduledAt) : IInternalMessage
    where TJob : IJob;
