using Frappe.Media.Infrastructure;

namespace Frappe.Media.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new MediaModule().Name).IsEqualTo("media");
}
