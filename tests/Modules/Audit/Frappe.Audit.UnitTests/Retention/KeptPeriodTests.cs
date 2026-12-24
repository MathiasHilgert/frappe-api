using System.Globalization;
using Frappe.Audit.Domain.Retention;

namespace Frappe.Audit.UnitTests.Retention;

public sealed class KeptPeriodTests
{
    private static readonly DateOnly First = new(2026, 2, 2);

    [Test]
    [Arguments(nameof(KeptKind.Activity), "2026-03-02")]
    [Arguments(nameof(KeptKind.Access), "2026-03-02")]
    [Arguments(nameof(KeptKind.Address), "2026-02-09")]
    [Arguments(nameof(KeptKind.Device), "2026-03-02")]
    public async Task Period_IsAWeekOfAddresses_AndAMonthOfTheRest(string kind, string ends)
    {
        KeptPeriod period = new(Enum.Parse<KeptKind>(kind), First);

        await Assert.That(period.Ends).IsEqualTo(DateOnly.Parse(ends, CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task Period_HoldsItsFirstDay_AndNotTheDayItEnds()
    {
        KeptPeriod period = new(KeptKind.Address, First);

        await Assert.That(period.Holds(First.AddDays(-1))).IsFalse();
        await Assert.That(period.Holds(First)).IsTrue();
        await Assert.That(period.Holds(First.AddDays(6))).IsTrue();
        await Assert.That(period.Holds(First.AddDays(7))).IsFalse();
    }
}
