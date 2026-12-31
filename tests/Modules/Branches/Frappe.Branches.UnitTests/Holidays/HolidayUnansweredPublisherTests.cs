using Frappe.Branches.Application.Holidays.PublishHolidayUnanswered;
using Frappe.Branches.Contracts.Events;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays.Events;

namespace Frappe.Branches.UnitTests.Holidays;

public sealed class HolidayUnansweredPublisherTests
{
    [Test]
    public async Task HolidayUnanswered_IsPublishedWithPlainValues()
    {
        var happened = new HolidayUnanswered(
            new("AR", "labour-day", new(2027, 5, 1)),
            BranchId.New(),
            new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)
        );

        var published = new HolidayUnansweredPublisher().Map(happened);

        await Assert
            .That(published)
            .IsEqualTo(new HolidayUnansweredV1("AR", "labour-day", new(2027, 5, 1), happened.BranchId.Value));
    }
}
