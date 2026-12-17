using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Persistence.Internal.Webhooks;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Persistence.Tests;

public sealed class WebhookPayloadProtectorTests
{
    private static readonly WebhookNotification Notification = new("probes", "acme", "evt_1");
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes("""{ "paid": true }""");

    [Test]
    public async Task Protect_ThenUnprotect_ReturnsThePayload_AndNamesTheCurrentKey()
    {
        var protector = Protector("k2", ("k1", NewKey()), ("k2", NewKey()));

        var (keyId, value) = protector.Protect(Notification, Payload);

        await Assert.That(keyId).IsEqualTo("k2");
        await Assert.That(protector.Unprotect(Notification, keyId, value)).IsEquivalentTo(Payload);
    }

    [Test]
    public async Task Protect_NeverLeavesThePayloadReadable_AndNeverRepeatsACiphertext()
    {
        var protector = Protector("k1", ("k1", NewKey()));

        var first = protector.Protect(Notification, Payload).Protected;
        var second = protector.Protect(Notification, Payload).Protected;

        await Assert.That(Encoding.Latin1.GetString(first)).DoesNotContain("paid");
        await Assert.That(first).IsNotEquivalentTo(second);
        await Assert.That(first.Length).IsEqualTo(12 + Payload.Length + 16);
    }

    [Test]
    [Arguments("acme", "evt_2")]
    [Arguments("other", "evt_1")]
    [Arguments("acm", "e:evt_1")]
    public async Task Unprotect_ForAnotherNotification_Fails(string provider, string notificationId)
    {
        var protector = Protector("k1", ("k1", NewKey()));
        var (keyId, value) = protector.Protect(Notification, Payload);
        var other = new WebhookNotification("probes", provider, notificationId);

        await Assert.That(() => protector.Unprotect(other, keyId, value)).Throws<AuthenticationTagMismatchException>();
    }

    [Test]
    public async Task Unprotect_AfterTheKeyWasRotated_StillReadsWhatTheOldKeyWrote()
    {
        var old = NewKey();
        var (keyId, value) = Protector("k1", ("k1", old)).Protect(Notification, Payload);

        var rotated = Protector("k2", ("k1", old), ("k2", NewKey()));

        await Assert.That(rotated.Unprotect(Notification, keyId, value)).IsEquivalentTo(Payload);
    }

    [Test]
    public async Task Unprotect_WithAnotherKeyUnderTheSameId_Fails()
    {
        var (keyId, value) = Protector("k1", ("k1", NewKey())).Protect(Notification, Payload);

        var replaced = Protector("k1", ("k1", NewKey()));

        await Assert
            .That(() => replaced.Unprotect(Notification, keyId, value))
            .Throws<AuthenticationTagMismatchException>();
    }

    [Test]
    public async Task Unprotect_WithAKeyThatIsGone_Fails_NamingIt()
    {
        var (keyId, value) = Protector("k1", ("k1", NewKey())).Protect(Notification, Payload);

        var without = Protector("k2", ("k2", NewKey()));

        var failure = await Assert
            .That(() => without.Unprotect(Notification, keyId, value))
            .Throws<CryptographicException>();
        await Assert.That(failure!.Message).Contains("k1");
    }

    [Test]
    public async Task Unprotect_OfSomethingTooShortToBeACiphertext_Fails()
    {
        var protector = Protector("k1", ("k1", NewKey()));

        await Assert.That(() => protector.Unprotect(Notification, "k1", new byte[27])).Throws<CryptographicException>();
    }

    [Test]
    [Arguments(null, false)]
    [Arguments("", false)]
    [Arguments("not base64", false)]
    [Arguments("c2hvcnQ=", false)]
    [Arguments("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==", false)]
    [Arguments("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", true)]
    public async Task IsKey_AcceptsOnly32BytesInBase64(string? value, bool expected) =>
        await Assert.That(WebhookPayloadProtector.IsKey(value)).IsEqualTo(expected);

    [Test]
    public async Task Validator_AcceptsAUsableKey_AndNamesEveryProblem()
    {
        var validator = new WebhookOptionsValidator();
        var good = Options("k1", ("k1", NewKey()));
        var bad = Options("k9", ("k1", "c2hvcnQ="));

        var failure = validator.Validate(name: null, bad);

        await Assert.That(validator.Validate(name: null, good).Succeeded).IsTrue();
        await Assert.That(failure.Failed).IsTrue();
        await Assert.That(failure.FailureMessage).Contains("k9");
        await Assert.That(failure.FailureMessage).Contains("Keys:k1");
    }

    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static WebhookPayloadProtector Protector(string currentKeyId, params (string Id, string Key)[] keys) =>
        new(Microsoft.Extensions.Options.Options.Create(Options(currentKeyId, keys)));

    private static WebhookOptions Options(string currentKeyId, params (string Id, string Key)[] keys)
    {
        var options = new WebhookOptions { CurrentKeyId = currentKeyId };
        foreach (var (id, key) in keys)
            options.Keys[id] = key;

        return options;
    }
}
