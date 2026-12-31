using Frappe.Branches.Infrastructure;

namespace Frappe.Branches.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new BranchesModule().Name).IsEqualTo("branches");
}
