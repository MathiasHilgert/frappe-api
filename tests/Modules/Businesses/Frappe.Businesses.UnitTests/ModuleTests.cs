using Frappe.Businesses.Infrastructure;

namespace Frappe.Businesses.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new BusinessesModule().Name).IsEqualTo("businesses");
}
