using System.Net;
using Amazon.S3;
using Frappe.Audit.Infrastructure.Seals;
using Microsoft.Extensions.Options;

namespace Frappe.Audit.UnitTests.Seals;

/// <summary>What is done with each answer of the store. That a real one gives them is held by <c>SealTests</c>.</summary>
public sealed class SealStoreTests
{
    private const string Text = """{"run":42,"by":"Ñandú"}""";
    private const long Run = 42;

    [Test]
    public async Task Copy_IsAskedToBeWrittenOnce_WhereNoTenantReaches()
    {
        await using var store = await FakeStore.StartAsync((_, _) => new(HttpStatusCode.OK));

        var isKept = await KeepAsync(store);

        await Assert.That(isKept).IsTrue();
        var asked = store.AskedFor("PUT").Single();
        await Assert.That(asked.Path).IsEqualTo("/seals/platform/audit/seals/0000000042.json");
        await Assert.That(asked.IfNoneMatch).IsEqualTo("*");
        await Assert.That(asked.ContentType).IsEqualTo("application/json; charset=utf-8");
        await Assert.That(asked.Body).Contains(Text);
        await Assert.That(store.AskedFor("GET")).IsEmpty();
    }

    /// <summary>The answer of the first time was lost: it is there, and nobody has to know.</summary>
    [Test]
    [Arguments(HttpStatusCode.PreconditionFailed)]
    [Arguments(HttpStatusCode.Conflict)]
    public async Task CopyThatIsThere_IsKept_WhenItSaysTheSame(HttpStatusCode refusal)
    {
        await using var same = await HoldingAsync(Text, refusal);
        await using var other = await HoldingAsync(Text.ToUpperInvariant(), refusal);

        await Assert.That(await KeepAsync(same)).IsTrue();
        await Assert.That(await KeepAsync(other)).IsFalse();
        await Assert.That(other.AskedFor("PUT").Count).IsEqualTo(1);
    }

    [Test]
    public async Task CopyTheStoreGaveToNobody_IsAskedForAgain()
    {
        await using var store = await FakeStore.StartAsync(
            (asked, before) =>
                (asked.Method, before) switch
                {
                    ("PUT", < 2) => new(HttpStatusCode.Conflict),
                    ("PUT", _) => new(HttpStatusCode.OK),
                    _ => new(HttpStatusCode.NotFound),
                }
        );

        await Assert.That(await KeepAsync(store)).IsTrue();
        await Assert.That(store.AskedFor("PUT").Count).IsEqualTo(3);
    }

    [Test]
    public async Task CopyTheStoreNeverTakes_Fails_AndIsNotAskedForEver()
    {
        await using var store = await FakeStore.StartAsync(
            (asked, _) => new(asked.Method is "PUT" ? HttpStatusCode.Conflict : HttpStatusCode.NotFound)
        );

        await Assert.That(() => KeepAsync(store)).Throws<AmazonS3Exception>();
        await Assert.That(store.AskedFor("PUT").Count).IsEqualTo(3);
    }

    /// <summary>Whoever is not let in is not told that it is there, nor that it is not.</summary>
    [Test]
    public async Task StoreThatRefuses_IsNoAnswer()
    {
        await using var store = await FakeStore.StartAsync((_, _) => new(HttpStatusCode.Forbidden));

        await Assert.That(() => KeepAsync(store)).Throws<AmazonS3Exception>();
        await Assert.That(store.AskedFor("GET")).IsEmpty();
        await Assert.That(() => ReadAsync(store)).Throws<AmazonS3Exception>();
    }

    [Test]
    public async Task Copy_IsReadAsItWasWritten_AndIsNothingWhenItIsNotThere()
    {
        await using var full = await HoldingAsync(Text, HttpStatusCode.PreconditionFailed);
        await using var empty = await FakeStore.StartAsync((_, _) => new(HttpStatusCode.NotFound));

        await Assert.That(await ReadAsync(full)).IsEqualTo(Text);
        await Assert.That(full.AskedFor("GET").Single().Path).IsEqualTo("/seals/platform/audit/seals/0000000042.json");
        await Assert.That(await ReadAsync(empty)).IsNull();
    }

    [Test]
    [Arguments(nameof(SealCopyOptions.Endpoint))]
    [Arguments(nameof(SealCopyOptions.Bucket))]
    [Arguments(nameof(SealCopyOptions.Region))]
    [Arguments(nameof(SealCopyOptions.AccessKey))]
    [Arguments(nameof(SealCopyOptions.SecretKey))]
    public async Task IncompleteConfiguration_IsRefused_AndSaysWhatIsMissing(string setting)
    {
        var options = OptionsOf("http://store:8333/");
        typeof(SealCopyOptions).GetProperty(setting)!.SetValue(options, value: null);

        var result = new SealCopyOptionsValidator().Validate(name: null, options);

        await Assert.That(result.Failed).IsTrue();
        await Assert.That(result.FailureMessage).Contains(setting);
        await Assert
            .That(new SealCopyOptionsValidator().Validate(name: null, OptionsOf("http://store:8333/")).Succeeded)
            .IsTrue();
    }

    /// <summary>What goes there is what tells whether somebody changed the audit, and the store is on another machine.</summary>
    [Test]
    [Arguments("https://s3.example.com/", true)]
    [Arguments("http://seaweedfs:8333/", true)]
    [Arguments("http://127.0.0.1:8333/", true)]
    [Arguments("http://s3.example.com/", false)]
    [Arguments("s3.example.com", false)]
    [Arguments("ftp://store/", false)]
    public async Task Address_IsWhole_AndNobodyReadsWhatGoesThere(string address, bool isTaken)
    {
        var result = new SealCopyOptionsValidator().Validate(name: null, OptionsOf(address));

        await Assert.That(result.Succeeded).IsEqualTo(isTaken);
    }

    private static Task<FakeStore> HoldingAsync(string text, HttpStatusCode refusal) =>
        FakeStore.StartAsync((asked, _) => asked.Method is "PUT" ? new(refusal) : new(HttpStatusCode.OK, text));

    private static async Task<bool> KeepAsync(FakeStore store)
    {
        using SealStore copies = new(Options.Create(OptionsOf(store.Address)));
        return await copies.KeepAsync(Run, Text, CancellationToken.None);
    }

    private static async Task<string?> ReadAsync(FakeStore store)
    {
        using SealStore copies = new(Options.Create(OptionsOf(store.Address)));
        return await copies.ReadAsync(Run, CancellationToken.None);
    }

    private static SealCopyOptions OptionsOf(string address) =>
        new()
        {
            Endpoint = new Uri(address, UriKind.RelativeOrAbsolute),
            Bucket = "seals",
            AccessKey = "key",
            SecretKey = "secret",
        };
}
