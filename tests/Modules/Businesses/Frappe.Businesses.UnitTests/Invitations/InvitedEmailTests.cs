using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.UnitTests.Invitations;

public sealed class InvitedEmailTests
{
    [Test]
    public async Task AccentsBeforeTheAt_AreRefused_SinceNoMailGetsThere()
    {
        await Assert.That(InvitedEmail.Create("niño@example.com").Error.Code).IsEqualTo(InvitedEmail.InvalidCode);
        await Assert.That(InvitedEmail.Create("Ana@Peña.example").Value.Value).IsEqualTo("ana@peña.example");
    }
}
