using Frappe.Audit.Domain.Retention;
using Frappe.Audit.Domain.Retention.Events;

namespace Frappe.Audit.UnitTests.Retention;

public sealed class PurgeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly KeptPeriod Period = new(KeptKind.Device, new(2025, 11, 1));

    [Test]
    public async Task PurgeThatIsPlanned_SaysOfWhat_AndTellsNobodyYet()
    {
        var purge = Purge.Plan(Period, entries: 5, Now);

        await Assert.That(purge.Period).IsEqualTo(Period);
        await Assert.That(purge.Entries).IsEqualTo(5);
        await Assert.That(purge.PlannedAt).IsEqualTo(Now);
        await Assert.That(purge.PurgedAt).IsNull();
        await Assert.That(purge.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task PurgeThatIsDone_IsToldOnce()
    {
        var purge = Purge.Plan(Period, entries: 5, Now);

        purge.Settle(Now.AddHours(1));
        purge.Settle(Now.AddHours(2));

        await Assert.That(purge.PurgedAt).IsEqualTo(Now.AddHours(1));
        await Assert
            .That(purge.DomainEvents.Single())
            .IsEqualTo(new PeriodPurged(Period.Kind, Period.Starts, Entries: 5, Now.AddHours(1)));
    }
}
