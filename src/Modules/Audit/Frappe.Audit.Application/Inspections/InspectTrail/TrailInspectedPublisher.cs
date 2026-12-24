using Frappe.Audit.Contracts.Events;
using Frappe.Audit.Domain.Inspections.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Audit.Application.Inspections.InspectTrail;

internal sealed class TrailInspectedPublisher : IPublisher<TrailInspected, TrailInspectedV1>
{
    public TrailInspectedV1 Map(TrailInspected domainEvent) =>
        new(domainEvent.InspectionId.Value, domainEvent.InspectedAt);
}
