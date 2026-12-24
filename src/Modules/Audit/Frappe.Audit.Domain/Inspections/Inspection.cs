using Frappe.Audit.Domain.Inspections.Events;
using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Inspections;

/// <summary>
/// That whoever runs the platform read the audit of a tenant. It is of that tenant, who is told by its audit and by an event.
/// Who it was and why is in the audit, for whoever runs the platform.
/// </summary>
[AuditReadBy("audit.entry.view")]
internal sealed class Inspection : AggregateRoot<InspectionId>
{
    private Inspection(InspectionId id, int entries, DateTimeOffset inspectedAt)
        : base(id)
    {
        Entries = entries;
        InspectedAt = inspectedAt;
    }

    /// <summary>How many entries they were shown.</summary>
    public int Entries { get; private set; }

    public DateTimeOffset InspectedAt { get; private set; }

    public static Inspection Record(int entries, DateTimeOffset now)
    {
        var inspection = new Inspection(InspectionId.New(), entries, now);
        inspection.Raise(new TrailInspected(inspection.Id, entries, now));
        return inspection;
    }
}
