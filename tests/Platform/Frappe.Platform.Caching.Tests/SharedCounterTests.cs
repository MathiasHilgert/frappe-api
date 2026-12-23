using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Frappe.Platform.Caching.Tests;

/// <summary>A counter is one for every replica, and says when there is none and when nobody can tell.</summary>
[ClassDataSource<Valkey>(Shared = SharedType.PerClass)]
public sealed class SharedCounterTests(Valkey valkey)
{
    private readonly string _id = Guid.NewGuid().ToString("N");

    [Test]
    public async Task ManyAtOnce_AreEachANumberOfTheirOwn()
    {
        await using var one = Replica();
        await using var other = Replica();
        using var together = new Barrier(20);

        var numbers = await Task.WhenAll(
            Enumerable
                .Range(0, 20)
                .Select(index =>
                    Task.Run(async () =>
                    {
                        together.SignalAndWait();
                        return await AddAsync(index % 2 == 0 ? one : other);
                    })
                )
        );

        await Assert.That(numbers.Order()).IsEquivalentTo(Enumerable.Range(1, 20).Select(number => (long?)number));
        await Assert.That(await Counters(one).ReadAsync(_id, CancellationToken.None)).IsEqualTo(20);
    }

    [Test]
    public async Task OneThatIsForgotten_StartsAgain()
    {
        await using var replica = Replica();
        await AddAsync(replica);
        await AddAsync(replica);

        await Counters(replica).ForgetAsync(_id, CancellationToken.None);
        var none = await Counters(replica).ReadAsync(_id, CancellationToken.None);

        await Assert.That(none).IsEqualTo(0);
        await Assert.That(await AddAsync(replica)).IsEqualTo(1);
    }

    [Test]
    public async Task Counter_EndsWithItsLifetime()
    {
        await using var replica = Replica();
        await AddAsync(replica);
        await AddAsync(replica);
        await using var connection = await ConnectionMultiplexer.ConnectAsync(valkey.ConnectionString);

        var left = await connection.GetDatabase().KeyTimeToLiveAsync($"frappe:counters:{_id}");

        await Assert.That(left!.Value).IsGreaterThan(TimeSpan.Zero);
        await Assert.That(left.Value).IsLessThanOrEqualTo(TimeSpan.FromHours(1));
    }

    [Test]
    public async Task StoreOutOfReach_IsNotAZero()
    {
        await using var replica = Replica("127.0.0.1:1");

        await Assert.That(await AddAsync(replica)).IsNull();
        await Assert.That(await Counters(replica).ReadAsync(_id, CancellationToken.None)).IsNull();
        await Counters(replica).ForgetAsync(_id, CancellationToken.None);
    }

    private static ISharedCounters Counters(ServiceProvider replica) => replica.GetRequiredService<ISharedCounters>();

    private ValueTask<long?> AddAsync(ServiceProvider replica) =>
        Counters(replica).AddAsync(_id, TimeSpan.FromHours(1), CancellationToken.None);

    private ServiceProvider Replica(string? connectionString = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([
                new($"{CacheOptions.Section}:ConnectionString", connectionString ?? valkey.ConnectionString),
            ])
            .Build();
        return new ServiceCollection()
            .AddLogging()
            .AddFrappeCaching(configuration)
            .BuildServiceProvider(validateScopes: true);
    }
}
