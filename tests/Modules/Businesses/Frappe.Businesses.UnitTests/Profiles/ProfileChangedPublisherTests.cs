using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles.Events;

namespace Frappe.Businesses.UnitTests.Profiles;

public sealed class ProfileChangedPublisherTests
{
    [Test]
    public async Task ProfileChanged_IsPublishedWithPlainValues()
    {
        ProfileChanged happened = new(BusinessId.New(), BusinessBuilder.Now);

        var published = new ProfileChangedPublisher().Map(happened);

        await Assert.That(published).IsEqualTo(new ProfileChangedV1(happened.BusinessId.Value, happened.ChangedAt));
    }
}
