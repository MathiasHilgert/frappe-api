using Frappe.Geo.Infrastructure;

namespace Frappe.Geo.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new GeoModule().Name).IsEqualTo("geo");
}
