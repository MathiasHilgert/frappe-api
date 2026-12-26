using System.Security.Cryptography;
using Frappe.Api;
using Frappe.Jobs;
using Frappe.Platform.Scheduling;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>The ring of Data Protection is shared by every host through PostgreSQL, which never sees what a key is.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(KeyRingTests))]
public sealed class KeyRingTests(HostsApp app)
{
    private const string Job = "platform.reencrypt_personal_data";

    private static readonly DateTimeOffset Tick = new(2026, 12, 26, 3, 30, 0, TimeSpan.Zero);

    /// <summary>The configuration of a host once a new master key is the current one and the old one is still there.</summary>
    private static readonly Dictionary<string, string?> Rotated = new(StringComparer.Ordinal)
    {
        ["PersonalData:Keys:k2"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["PersonalData:CurrentKeyId"] = "k2",
    };

    [Before(Test)]
    public Task EmptyTheRingAsync() => app.ExecuteAsOwnerAsync("DELETE FROM platform.data_protection_keys");

    [Test]
    public async Task ValueOneHostProtects_IsReadableInAnother_BecauseTheRingIsInPostgreSql()
    {
        await using var api = new HostFactory<ApiHost>(app);
        await using var jobs = new HostFactory<JobsHost>(app);

        var token = Protector(api.Services).Protect("hello");

        await Assert.That(Protector(jobs.Services).Unprotect(token)).IsEqualTo("hello");
        await Assert.That(await StoredAsync()).IsNotEmpty();
    }

    /// <summary>
    /// The name of the type that reads it is stored with each key, so it is a promise to every key there is: with another
    /// name, or another version of the assembly, a host cannot read them.
    /// </summary>
    [Test]
    public async Task Key_IsStoredOnlyAsCiphertext_WithTheNameOfWhatReadsIt()
    {
        await using var api = new HostFactory<ApiHost>(app);
        Protector(api.Services).Protect("hello");

        var stored = await StoredAsync();

        await Assert.That(stored).DoesNotContain("masterKey").And.DoesNotContain("requiresEncryption");
        await Assert.That(stored).Contains("<platformSecret xmlns=\"\">k1:");
        await Assert
            .That(stored)
            .Contains(
                "decryptorType=\"Frappe.Platform.Persistence.Internal.KeyRing.KeyRingDecryptor, "
                    + "Frappe.Platform.Persistence, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null\""
            );
    }

    [Test]
    public async Task KeyOfARetiredMasterKey_IsProtectedWithTheCurrentOne_AndStillReadsWhatItProtected()
    {
        string token;
        await using (var before = new HostFactory<ApiHost>(app))
            token = Protector(before.Services).Protect("hello");

        await Assert.That(await ReencryptAsync()).IsEqualTo(JobOutcome.Completed);

        await Assert.That(await StoredAsync()).Contains(">k2:").And.DoesNotContain(">k1:");
        await AssertIsReadWithoutTheOldKeyAsync(token);
    }

    [Test]
    public async Task KeyStoredInTheClear_IsProtected_AndStillReadsWhatItProtected()
    {
        string token;
        await using (var before = new HostFactory<ApiHost>(app, configure: StoreInTheClear))
            token = Protector(before.Services).Protect("hello");

        await Assert.That(await StoredAsync()).Contains("masterKey");

        await Assert.That(await ReencryptAsync()).IsEqualTo(JobOutcome.Completed);

        await Assert.That(await StoredAsync()).Contains(">k2:").And.DoesNotContain("masterKey");
        await AssertIsReadWithoutTheOldKeyAsync(token);
    }

    /// <summary>The run fails, so nobody retires a master key that is still needed, and the key is left as it was.</summary>
    [Test]
    public async Task KeyNoMasterKeyReads_FailsTheRun_AndIsLeftAsItIs()
    {
        await using (var before = new HostFactory<ApiHost>(app))
            Protector(before.Services).Protect("hello");
        await app.ExecuteAsOwnerAsync("UPDATE platform.data_protection_keys SET xml = replace(xml, '>k1:', '>lost:')");
        var stored = await StoredAsync();

        await Assert.That(await ReencryptAsync()).IsEqualTo(JobOutcome.Failed);

        // The host that ran it made itself a new key, as it cannot read this one.
        await Assert.That(await StoredAsync()).Contains(stored);
    }

    /// <summary>One key nobody can read keeps no other from being protected.</summary>
    [Test]
    public async Task KeyWithNoSecret_FailsTheRun_AndTheOthersAreProtected()
    {
        await using (var before = new HostFactory<ApiHost>(app, configure: StoreInTheClear))
            Protector(before.Services).Protect("hello");
        await app.ExecuteAsOwnerAsync(
            """
            INSERT INTO platform.data_protection_keys (friendly_name, xml)
            SELECT 'broken', regexp_replace(xml, '<masterKey.*</masterKey>',
                '<encryptedSecret decryptorType="Frappe.Platform.Persistence.Internal.KeyRing.KeyRingDecryptor, Frappe.Platform.Persistence" xmlns="http://schemas.asp.net/2015/03/dataProtection" />')
            FROM platform.data_protection_keys
            """
        );

        await Assert.That(await ReencryptAsync()).IsEqualTo(JobOutcome.Failed);

        await Assert.That(await StoredAsync()).DoesNotContain("masterKey").And.Contains(">k2:");
    }

    private static IDataProtector Protector(IServiceProvider services) =>
        services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");

    /// <summary>As the hosts stored it before the ring was protected.</summary>
    private static void StoreInTheClear(IServiceCollection services) =>
        services.PostConfigure<KeyManagementOptions>(ring => ring.XmlEncryptor = null);

    private async Task<string> StoredAsync() =>
        await app.ScalarAsOwnerAsync<string>(
            "SELECT string_agg(xml, '' ORDER BY id) FROM platform.data_protection_keys"
        ) ?? string.Empty;

    private async Task<JobOutcome> ReencryptAsync()
    {
        await using var jobs = new HostFactory<JobsHost>(app, overrides: Rotated);
        return await jobs.Services.GetRequiredService<JobLauncher>().RunAsync(Job, Tick, CancellationToken.None);
    }

    private async Task AssertIsReadWithoutTheOldKeyAsync(string token)
    {
        Dictionary<string, string?> retired = new(Rotated, StringComparer.Ordinal)
        {
            ["PersonalData:Keys:k1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        };
        await using var after = new HostFactory<ApiHost>(app, overrides: retired);
        await Assert.That(Protector(after.Services).Unprotect(token)).IsEqualTo("hello");
    }
}
