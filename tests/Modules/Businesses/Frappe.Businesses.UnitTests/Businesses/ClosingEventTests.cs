using Frappe.Businesses.Application.Closing.CloseBusiness;
using Frappe.Businesses.Application.Closing.ReopenBusiness;
using Frappe.Businesses.Application.Housekeeping.SettleBusiness;
using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>What the other modules are told when a business closes: when, never who did it.</summary>
public sealed class ClosingEventTests
{
    private static readonly DateTimeOffset Now = BusinessBuilder.Now;

    private readonly BusinessId _business = BusinessId.New();
    private readonly PersonId _juana = new(Guid.CreateVersion7());

    [Test]
    public async Task EachMoment_IsTold()
    {
        var closed = new BusinessClosedPublisher().Map(new(_business, _juana, Now, Now.AddDays(30)));
        var reopened = new BusinessReopenedPublisher().Map(new(_business, _juana, Now));
        var archived = new BusinessArchivedPublisher().Map(new(_business, Now));

        await Assert.That(closed).IsEqualTo(new BusinessClosedV1(_business.Value, Now, Now.AddDays(30)));
        await Assert.That(reopened).IsEqualTo(new BusinessReopenedV1(_business.Value, Now));
        await Assert.That(archived).IsEqualTo(new BusinessArchivedV1(_business.Value, Now));
    }
}
