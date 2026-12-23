using Frappe.Audit.Infrastructure;

namespace Frappe.Audit.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new AuditModule().Name).IsEqualTo("audit");
}
