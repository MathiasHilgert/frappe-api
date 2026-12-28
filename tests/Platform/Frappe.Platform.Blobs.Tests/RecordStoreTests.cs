using System.Net;
using Amazon.S3;
using Frappe.Platform.Application.Abstractions.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Tests;

/// <summary>What a record store does with each answer. That a real one gives them is held by the tests of the audit.</summary>
public sealed class RecordStoreTests
{
    private const string Text = """{"run":42,"by":"Ñandú"}""";
    private static readonly BlobName Name = BlobName.Of("audit", "seals", "42.json");

    [Test]
    public async Task Record_IsAskedToBeWrittenOnce_WhereNoTenantReaches()
    {
        await using var store = await FakeStore.StartAsync((_, _) => new(HttpStatusCode.OK));

        var isKept = await KeepAsync(store);

        await Assert.That(isKept).IsTrue();
        var asked = store.AskedFor("PUT").Single();
        await Assert.That(asked.Path).IsEqualTo("/records/platform/audit/seals/42.json");
        await Assert.That(asked.IfNoneMatch).IsEqualTo("*");
        await Assert.That(asked.ContentType).IsEqualTo("application/json; charset=utf-8");
        await Assert.That(asked.Body).Contains(Text);
        await Assert.That(store.AskedFor("GET")).IsEmpty();
    }

    /// <summary>The answer of the first time was lost: it is there, and nobody has to know.</summary>
    [Test]
    [Arguments(HttpStatusCode.PreconditionFailed)]
    [Arguments(HttpStatusCode.Conflict)]
    public async Task RecordThatIsThere_IsKept_WhenItSaysTheSame(HttpStatusCode refusal)
    {
        await using var same = await HoldingAsync(Text, refusal);
        await using var other = await HoldingAsync(Text.ToUpperInvariant(), refusal);

        await Assert.That(await KeepAsync(same)).IsTrue();
        await Assert.That(await KeepAsync(other)).IsFalse();
        await Assert.That(other.AskedFor("PUT").Count).IsEqualTo(1);
    }

    [Test]
    public async Task RecordTheStoreGaveToNobody_IsAskedForAgain()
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
    public async Task RecordTheStoreNeverTakes_Fails_AndIsNotAskedForEver()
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
    public async Task Record_IsReadAsItWasWritten_AndIsNothingWhenItIsNotThere()
    {
        await using var full = await HoldingAsync(Text, HttpStatusCode.PreconditionFailed);
        await using var empty = await FakeStore.StartAsync((_, _) => new(HttpStatusCode.NotFound));

        await Assert.That(await ReadAsync(full)).IsEqualTo(Text);
        await Assert.That(full.AskedFor("GET").Single().Path).IsEqualTo("/records/platform/audit/seals/42.json");
        await Assert.That(await ReadAsync(empty)).IsNull();
    }

    [Test]
    [Arguments("Endpoint")]
    [Arguments("Bucket")]
    [Arguments("AccessKey")]
    [Arguments("SecretKey")]
    public async Task IncompleteConfiguration_IsRefused(string setting)
    {
        await using var provider = Build("http://store:8333/", without: setting);

        var read = () => provider.GetRequiredService<IOptions<BlobOptions>>().Value;

        await Assert.That(read).Throws<OptionsValidationException>();
    }

    private static Task<FakeStore> HoldingAsync(string text, HttpStatusCode refusal) =>
        FakeStore.StartAsync((asked, _) => asked.Method is "PUT" ? new(refusal) : new(HttpStatusCode.OK, text));

    private static async Task<bool> KeepAsync(FakeStore store)
    {
        await using var provider = Build(store.Address);
        return await provider
            .GetRequiredService<IRecordStore>()
            .KeepAsync("records", Name, Text, CancellationToken.None);
    }

    private static async Task<string?> ReadAsync(FakeStore store)
    {
        await using var provider = Build(store.Address);
        return await provider.GetRequiredService<IRecordStore>().ReadAsync("records", Name, CancellationToken.None);
    }

    private static ServiceProvider Build(string address, string? without = null)
    {
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            [$"{BlobOptions.Section}:Endpoint"] = address,
            [$"{BlobOptions.Section}:Bucket"] = "frappe",
            [$"{BlobOptions.Section}:AccessKey"] = "key",
            [$"{BlobOptions.Section}:SecretKey"] = "secret",
        };
        if (without is not null)
            settings[$"{BlobOptions.Section}:{without}"] = string.Empty;

        return new ServiceCollection()
            .AddFrappeBlobs(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider();
    }
}
