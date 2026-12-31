using System.Security.Cryptography;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Tests;

public sealed class PersonalDataProtectorTests
{
    // Known answers computed with an independent implementation (HKDF-SHA256, AES-256-GCM, HMAC-SHA256). The keys count
    // from 0 to 63: they protect nothing.
    private const string MasterKey = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8="; // gitleaks:allow
    private const string LookupKey = "ICEiIyQlJicoKSorLC0uLzAxMjM0NTY3ODk6Ozw9Pj8="; // gitleaks:allow
    private const string KnownCiphertext = "k1:ZGVmZ2hpamtsbW5vN0leEvZx3S93x4kve7ymlvVigpF+rKSgHgVwdLHy8Q==";
    private const string KnownHash = "B749D3035FDD0233014108ED36DD72160A8E2D4D9CEA77427A08C09B644B38D2";
    private const string Plaintext = "ada@example.com";

    private static readonly Guid Tenant = Guid.Parse("0193b3a0-0000-7000-8000-000000000001");
    private static readonly Guid OtherTenant = Guid.Parse("0193b3a0-0000-7000-8000-000000000002");
    private static readonly PersonalLocation Location = new("widgets.widgets", "contact", "row-1");
    private static readonly byte[] Nonce = [100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111];

    [Test]
    public async Task Protect_WithAKnownNonce_ProducesTheKnownCiphertext()
    {
        var ciphertext = Protector().Protect(Tenant, Location, Plaintext, Nonce);

        await Assert.That(ciphertext).IsEqualTo(KnownCiphertext);
    }

    [Test]
    public async Task Unprotect_OfTheKnownCiphertext_ReturnsThePlaintext()
    {
        var plaintext = Protector().Unprotect(Tenant, Location, KnownCiphertext);

        await Assert.That(plaintext).IsEqualTo(Plaintext);
    }

    /// <summary>
    /// The id begins every ciphertext, and what keeps only ASCII would lose the letter that tells the key.
    /// </summary>
    [Test]
    [Arguments("k2", true)]
    [Arguments("2027-01_b.1", true)]
    [Arguments("año", false)]
    [Arguments("k:2", false)]
    [Arguments("k 2", false)]
    [Arguments("", false)]
    public async Task KeyId_IsOfPlainLettersAndDigits(string id, bool isTaken)
    {
        PersonalDataOptions options = new() { CurrentKeyId = id, LookupKey = LookupKey };
        options.Keys[id] = MasterKey;

        var act = () => new PersonalDataProtector(Options.Create(options)).Protect(Tenant, Location, Plaintext);

        if (isTaken)
            await Assert.That(act()).StartsWith($"{id}:");
        else
            await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Protect_Twice_UsesADifferentNonceEachTime()
    {
        var protector = Protector();

        var first = protector.Protect(Tenant, Location, Plaintext);
        var second = protector.Protect(Tenant, Location, Plaintext);

        await Assert.That(first).IsNotEqualTo(second);
        await Assert.That(protector.Unprotect(Tenant, Location, second)).IsEqualTo(Plaintext);
    }

    [Test]
    [Arguments("widgets.other", "contact", "row-1")]
    [Arguments("widgets.widgets", "email", "row-1")]
    [Arguments("widgets.widgets", "contact", "row-2")]
    public async Task Unprotect_AtAnotherLocation_Fails(string table, string column, string rowId)
    {
        var protector = Protector();

        var act = () => protector.Unprotect(Tenant, new PersonalLocation(table, column, rowId), KnownCiphertext);

        await Assert.That(act).Throws<AuthenticationTagMismatchException>();
    }

    [Test]
    public async Task Unprotect_ForAnotherTenant_Fails()
    {
        var protector = Protector();

        var act = () => protector.Unprotect(OtherTenant, Location, KnownCiphertext);

        await Assert.That(act).Throws<AuthenticationTagMismatchException>();
    }

    [Test]
    public async Task RotatedKey_EncryptsNewValuesAndStillDecryptsOldOnes()
    {
        var rotated = Protector(currentKeyId: "k2", ("k1", MasterKey), ("k2", LookupKey));

        var fresh = rotated.Protect(Tenant, Location, Plaintext);

        await Assert.That(fresh).StartsWith("k2:");
        await Assert.That(rotated.Unprotect(Tenant, Location, fresh)).IsEqualTo(Plaintext);
        await Assert.That(rotated.Unprotect(Tenant, Location, KnownCiphertext)).IsEqualTo(Plaintext);
    }

    [Test]
    public async Task Unprotect_WithAnUnknownKeyId_Fails()
    {
        var protector = Protector(currentKeyId: "k2", ("k2", MasterKey));

        var act = () => protector.Unprotect(Tenant, Location, KnownCiphertext);

        await Assert.That(act).Throws<CryptographicException>();
    }

    [Test]
    public async Task Hash_OfAKnownValue_IsTheKnownHmac()
    {
        var hash = Protector().Hash(Tenant, Plaintext);

        await Assert.That(Convert.ToHexString(hash)).IsEqualTo(KnownHash);
    }

    [Test]
    public async Task Hash_OfTheSameValue_DiffersBetweenTenants()
    {
        var protector = Protector();

        var same = protector.Hash(Tenant, Plaintext).SequenceEqual(protector.Hash(OtherTenant, Plaintext));

        await Assert.That(same).IsFalse();
    }

    [Test]
    public async Task Configuration_WithAKeyOfTheWrongSize_IsRejected()
    {
        var act = () => Protector(currentKeyId: "k1", ("k1", "c2hvcnQ="));

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Configuration_WhoseCurrentKeyIsNotListed_IsRejected()
    {
        var act = () => Protector(currentKeyId: "k9", ("k1", MasterKey));

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    private static PersonalDataProtector Protector() => Protector(currentKeyId: "k1", ("k1", MasterKey));

    private static PersonalDataProtector Protector(string currentKeyId, params (string Id, string Key)[] keys)
    {
        var options = new PersonalDataOptions { CurrentKeyId = currentKeyId, LookupKey = LookupKey };
        foreach (var (id, key) in keys)
            options.Keys[id] = key;

        return new PersonalDataProtector(Options.Create(options));
    }
}
