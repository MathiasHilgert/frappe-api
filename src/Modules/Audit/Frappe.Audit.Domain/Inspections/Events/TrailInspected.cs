using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Inspections.Events;

/// <summary>Whoever runs the platform read the audit of the tenant.</summary>
[Metric("audit.trail.inspected")]
internal sealed record TrailInspected(InspectionId InspectionId, int Entries, DateTimeOffset InspectedAt)
    : IDomainEvent;
