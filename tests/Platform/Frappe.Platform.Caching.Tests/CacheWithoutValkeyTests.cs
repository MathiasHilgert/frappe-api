using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Caching.Tests;

/// <summary>Nothing listens at the address: the cache has to be worth having with Valkey down.</summary>
public sealed class CacheWithoutValkeyTests
{
    private static readonly CacheKeys Keys = new(new Someone(new TenantId(Guid.CreateVersion7())), new English());

    [Test]
    public async Task Value_IsStillCreatedOnceAndDropped()
    {
        await using var provider = Build("127.0.0.1:1,password=secret");
        var scope = provider.CreateAsyncScope();
        await using var disposing = scope;
        var cache = scope.ServiceProvider.GetRequiredService<ICache>();
        var key = Keys.For("samples.number", "7");
        var created = 0;
        ValueTask<int> CreateAsync(CancellationToken token) => ValueTask.FromResult(++created);
        ValueTask<int> ReadAsync() =>
            cache.GetOrCreateAsync(key, CreateAsync, TimeSpan.FromMinutes(5), CancellationToken.None);

        await Assert.That(await ReadAsync()).IsEqualTo(1);
        await Assert.That(await ReadAsync()).IsEqualTo(1);

        await cache.InvalidateAsync(key, CancellationToken.None);

        await Assert.That(await ReadAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task FailureToCreate_ReachesTheCaller_AndIsNotKept()
    {
        await using var provider = Build("127.0.0.1:1");
        var scope = provider.CreateAsyncScope();
        await using var disposing = scope;
        var cache = scope.ServiceProvider.GetRequiredService<ICache>();
        var key = Keys.For("samples.number", "8");

        var failing = async () =>
            await cache.GetOrCreateAsync<int>(
                key,
                _ => throw new InvalidOperationException("no database"),
                TimeSpan.FromMinutes(5),
                CancellationToken.None
            );

        await Assert.That(failing).Throws<InvalidOperationException>();
        await Assert
            .That(
                await cache.GetOrCreateAsync(
                    key,
                    _ => ValueTask.FromResult(8),
                    TimeSpan.FromMinutes(5),
                    CancellationToken.None
                )
            )
            .IsEqualTo(8);
    }

    [Test]
    [Arguments("")]
    [Arguments("password=secret")]
    [Arguments("valkey:6379,nonsense=yes")]
    public async Task ConnectionStringNobodyCanRead_IsRefused_WithoutRepeatingIt(string connectionString)
    {
        await using var provider = Build(connectionString);

        var read = () => provider.GetRequiredService<IOptions<CacheOptions>>().Value;

        var refusal = await Assert.That(read).Throws<OptionsValidationException>();
        await Assert.That(refusal!.Message).DoesNotContain("secret");
    }

    private static ServiceProvider Build(string connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new($"{CacheOptions.Section}:ConnectionString", connectionString)])
            .Build();
        return new ServiceCollection()
            .AddFrappeTriggers()
            .AddFrappeCaching(configuration)
            .BuildServiceProvider(validateScopes: true);
    }

    private sealed record Someone(TenantId? TenantId) : ICurrentPrincipal
    {
        public PrincipalKind Kind => PrincipalKind.User;

        public string? SubjectId => "user-1";
    }

    private sealed record English : ICurrentLocale
    {
        public Locale Locale { get; } = Locale.Create("en").Value;
    }
}
