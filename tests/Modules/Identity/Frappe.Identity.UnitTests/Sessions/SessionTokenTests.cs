using Frappe.Identity.Domain.Sessions;

namespace Frappe.Identity.UnitTests.Sessions;

public sealed class SessionTokenTests
{
    [Test]
    public async Task TokenThatIsSentBack_HasTheHashThatWasKept()
    {
        var token = SessionToken.New();

        await Assert.That(SessionToken.Read(token.Value)!.Hash()).IsEquivalentTo(token.Hash());
    }

    [Test]
    [Arguments("")]
    [Arguments("alice")]
    [Arguments("not base64 at all, and long enough to be one")]
    [Arguments("AAAA")]
    public async Task WhatDoesNotLookLikeAToken_IsNotLookedFor(string value) =>
        await Assert.That(SessionToken.Read(value)).IsNull();
}
