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

    [Test]
    [Arguments("ana@peña.example")]
    [Arguments("Ana@XN--PEA-8MA.example")]
    [Arguments("ana@pen\u0303a.example")]
    [Arguments("ana@peña\u3002example")]
    public async Task DomainWrittenInAnotherWay_IsTheSameAddress(string written) =>
        await Assert.That(InvitedEmail.Create(written).Value.Value).IsEqualTo("ana@peña.example");

    [Test]
    public async Task DomainThatEndsInADot_IsNoAddress_WhateverTheDot()
    {
        await Assert.That(InvitedEmail.Create("ana@peña.example.").IsFailure).IsTrue();
        await Assert.That(InvitedEmail.Create("ana@peña.example\u3002").IsFailure).IsTrue();
    }
}
