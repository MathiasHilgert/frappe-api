using System.Buffers.Text;
using Frappe.Businesses.Application.Invitations;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure;
using Frappe.Businesses.Infrastructure.Invitations;
using Microsoft.Extensions.Options;

namespace Frappe.Businesses.UnitTests.Invitations;

/// <summary>A token opens an account and a business: only the platform makes one, and it says which link it is of.</summary>
public sealed class KeyedInvitationLinksTests
{
    private static readonly InvitationLink Link = new(OwnerInvitationId.New(), 3);

    [Test]
    public async Task Token_IsReadBack_AndIsTheSameEachTimeItIsMade()
    {
        var token = Links().TokenOf(Link);

        await Assert.That(Links().Read(token)).IsEqualTo(Link);
        await Assert.That(Links().TokenOf(Link)).IsEqualTo(token);
        await Assert.That(Links().TokenOf(Link with { Number = 4 })).IsNotEqualTo(token);
        await Assert.That(Uri.EscapeDataString(token)).IsEqualTo(token);
    }

    [Test]
    public async Task TokenOfAnotherKey_IsOfNobody() =>
        await Assert.That(Links(seed: 2).Read(Links().TokenOf(Link))).IsNull();

    /// <summary>Whoever has one link cannot make the one of another invitation, nor the next one of theirs.</summary>
    [Test]
    public async Task TokenWithAnyByteChanged_IsOfNobody()
    {
        var bytes = Base64Url.DecodeFromChars(Links().TokenOf(Link));

        for (var at = 0; at < bytes.Length; at++)
        {
            byte[] changed = [.. bytes];
            changed[at] ^= 1;
            await Assert.That(Links().Read(Base64Url.EncodeToString(changed))).IsNull();
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("not-a-token")]
    [Arguments("                                                                      ")]
    [Arguments("======================================================================")]
    [Arguments("ñññññññññññññññññññññññññññññññññññññññññññññññññññññññññññññññññññññññ")]
    public async Task WhatIsNoToken_IsOfNobody(string token) => await Assert.That(Links().Read(token)).IsNull();

    [Test]
    public async Task TokenWithMoreBehindIt_IsOfNobody() =>
        await Assert.That(Links().Read(Links().TokenOf(Link) + " ")).IsNull();

    private static KeyedInvitationLinks Links(byte seed = 1) =>
        new(
            Options.Create(
                new BusinessesOptions { InvitationKey = Convert.ToBase64String([.. Enumerable.Repeat(seed, 32)]) }
            )
        );
}
