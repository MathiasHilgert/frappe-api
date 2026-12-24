using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Retention.Events;

/// <summary>A period of the audit was over, and is gone.</summary>
[Metric("audit.period.purged")]
internal sealed record PeriodPurged(KeptKind Kind, DateOnly Starts, long Entries, DateTimeOffset PurgedAt)
    : IDomainEvent;
