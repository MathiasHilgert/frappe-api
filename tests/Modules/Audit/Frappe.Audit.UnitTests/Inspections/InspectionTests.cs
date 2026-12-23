using Frappe.Audit.Domain.Inspections;
using Frappe.Audit.Domain.Inspections.Events;

namespace Frappe.Audit.UnitTests.Inspections;

public sealed class InspectionTests
{
    [Test]
    public async Task Inspection_TellsTheTenantHowMuchWasRead()
    {
        DateTimeOffset now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

        var inspection = Inspection.Record(entries: 7, now);

        await Assert.That(inspection.Entries).IsEqualTo(7);
        await Assert.That(inspection.InspectedAt).IsEqualTo(now);
        await Assert
            .That(inspection.DomainEvents.Single())
            .IsEqualTo(new TrailInspected(inspection.Id, Entries: 7, now));
    }
}
