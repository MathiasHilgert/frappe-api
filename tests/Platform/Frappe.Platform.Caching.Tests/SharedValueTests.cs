using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Caching.Tests;

/// <summary>What one replica keeps is read by another as it was, through Valkey and not from its own memory.</summary>
[ClassDataSource<Valkey>(Shared = SharedType.PerClass)]
public sealed class SharedValueTests(Valkey valkey)
{
    /// <summary>A tuple keeps its values in fields: without them it came back empty, and nobody was told.</summary>
    [Test]
    public async Task Tuple_IsReadWhole_ByAnotherReplica()
    {
        var key = ContentKey.Of("samples.tuple", "1");
        Kept kept = new(("Palermo", 7), [("es", true)]);
        await using var writer = Build();
        await using var reader = Build();
        await writer
            .GetRequiredService<IContentMemory>()
            .RememberAsync(key, kept, TimeSpan.FromMinutes(5), CancellationToken.None);

        var read = await reader.GetRequiredService<IContentMemory>().RecallAsync<Kept>(key, CancellationToken.None);

        await Assert.That(read).IsNotNull();
        await Assert.That(read!.One).IsEqualTo(("Palermo", 7));
        await Assert.That(read.Several.Single()).IsEqualTo(("es", true));
    }

    private ServiceProvider Build()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new($"{CacheOptions.Section}:ConnectionString", valkey.ConnectionString)])
            .Build();
        return new ServiceCollection().AddFrappeTriggers().AddFrappeCaching(configuration).BuildServiceProvider();
    }

    private sealed record Kept((string Name, int Number) One, IReadOnlyList<(string Language, bool IsOn)> Several);
}
