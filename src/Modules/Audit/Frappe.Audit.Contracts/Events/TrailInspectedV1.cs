using Frappe.Platform.Contracts;

namespace Frappe.Audit.Contracts.Events;

/// <summary>
/// Whoever runs the platform read the audit of this tenant. Neither who nor why is told: the tenant sees it as done by the
/// support of the platform.
/// </summary>
/// <param name="InspectionId">Which time.</param>
/// <param name="InspectedAt">When.</param>
[Event("audit.trail.inspected")]
public sealed record TrailInspectedV1(Guid InspectionId, DateTimeOffset InspectedAt) : IIntegrationEvent;
