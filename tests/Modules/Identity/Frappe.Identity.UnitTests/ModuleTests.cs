using Frappe.Identity.Infrastructure;

namespace Frappe.Identity.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new IdentityModule().Name).IsEqualTo("identity");
}
