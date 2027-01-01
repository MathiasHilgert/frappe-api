using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.UnitTests.Subjects;

public sealed class EmailTests
{
    [Test]
    public async Task AccentsBeforeTheAt_AreRefused_SinceNoMailGetsThere()
    {
        await Assert.That(Email.Create("niño@example.com").Error.Code).IsEqualTo(Email.InvalidCode);
        await Assert.That(Email.Create("Ana@Peña.example").Value.Value).IsEqualTo("ana@peña.example");
    }
}
