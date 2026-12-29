using Frappe.Branches.Application.Branches.HideAddress;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Branches.UnitTests.Branches;

/// <summary>What an owner does also while the business is closing or suspended. Everything else waits until it works.</summary>
public sealed class AlwaysAllowedTests
{
    [Test]
    public async Task OnlyHidingAnAddress_IsNeverStopped()
    {
        var allowed = typeof(HideAddress)
            .Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(EvenWhenStoppedAttribute), inherit: false));

        await Assert.That(allowed.Single()).IsEqualTo(typeof(HideAddress));
    }
}
