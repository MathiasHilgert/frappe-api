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
    public async Task WorkOfATenant_ReadsAGlobalValue_KeepsNone_AndStillDropsOne()
    {
        var nobody = new Someone(TenantId: null);
        var tenant = new Someone(new TenantId(Guid.CreateVersion7()));
        var current = nobody;
        await using var provider = Build("127.0.0.1:1", () => current);
        async Task<string> ReadAsync(CacheKey key, Someone who, string creates)
        {
            current = who;
            await using var scope = provider.CreateAsyncScope();
            var cache = scope.ServiceProvider.GetRequiredService<ICache>();
            return await cache.GetOrCreateAsync(
                key,
                _ => ValueTask.FromResult(creates),
                TimeSpan.FromMinutes(5),
                CancellationToken.None
            );
        }

        foreach (var key in new[] { Keys.Global("samples.name", "9"), Keys.GlobalLocalized("samples.name", "9") })
        {
            // Nothing is there: the tenant is answered with what it creates, and nobody else is.
            await Assert.That(await ReadAsync(key, tenant, "the tenant's")).IsEqualTo("the tenant's");
            await Assert.That(await ReadAsync(key, tenant, "another")).IsEqualTo("another");
            await Assert.That(await ReadAsync(key, nobody, "everyone's")).IsEqualTo("everyone's");

            // Now it is there, and the tenant is served it.
            await Assert.That(await ReadAsync(key, tenant, "the tenant's")).IsEqualTo("everyone's");

            current = tenant;
            await using (var scope = provider.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<ICache>().InvalidateAsync(key, CancellationToken.None);

            await Assert.That(await ReadAsync(key, nobody, "the new one")).IsEqualTo("the new one");
        }
    }

    [Test]
    public async Task WhatIsRememberedOfAContent_IsRecalledByItsKeyAlone()
    {
        await using var provider = Build("127.0.0.1:1");
        var memory = provider.GetRequiredService<IContentMemory>();
        var key = ContentKey.Of("samples.text", "Entrada", "en");

        var before = await memory.RecallAsync<string>(key, CancellationToken.None);
        await memory.RememberAsync(key, "Starter", TimeSpan.FromMinutes(5), CancellationToken.None);

        await Assert.That(before).IsNull();
        await Assert.That(await memory.RecallAsync<string>(key, CancellationToken.None)).IsEqualTo("Starter");
        await Assert
            .That(await memory.RecallAsync<string>(ContentKey.Of("samples.text", "Otra", "en"), CancellationToken.None))
            .IsNull();
    }

    [Test]
    public async Task WhatATenantCreatesForAGlobalKey_ReachesNoOtherCallerAtTheSameTime()
    {
        var tenant = new Someone(new TenantId(Guid.CreateVersion7()));
        await using var provider = Build("127.0.0.1:1", () => tenant);
        var key = Keys.Global("samples.name", "11");
        var bothAreCreating = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var creating = 0;
        async Task<string> ReadAsync(string creates)
        {
            await using var scope = provider.CreateAsyncScope();
            var cache = scope.ServiceProvider.GetRequiredService<ICache>();
            return await cache.GetOrCreateAsync(
                key,
                async token =>
                {
                    if (Interlocked.Increment(ref creating) == 2)
                        bothAreCreating.SetResult();

                    await bothAreCreating.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
                    return creates;
                },
                TimeSpan.FromMinutes(5),
                CancellationToken.None
            );
        }

        var answers = await Task.WhenAll(ReadAsync("one"), ReadAsync("two"));

        await Assert.That(answers).IsEquivalentTo(["one", "two"]);
    }

    [Test]
    public async Task WorkWithNoTenant_CreatesAGlobalValue()
    {
        await using var provider = Build("127.0.0.1:1", () => new Someone(TenantId: null));
        var scope = provider.CreateAsyncScope();
        await using var disposing = scope;
        var cache = scope.ServiceProvider.GetRequiredService<ICache>();

        var value = await cache.GetOrCreateAsync(
            Keys.Global("samples.number", "10"),
            _ => ValueTask.FromResult(10),
            TimeSpan.FromMinutes(5),
            CancellationToken.None
        );

        await Assert.That(value).IsEqualTo(10);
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

    private static ServiceProvider Build(string connectionString, Func<ICurrentPrincipal>? principal = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new($"{CacheOptions.Section}:ConnectionString", connectionString)])
            .Build();
        var services = new ServiceCollection().AddFrappeTriggers().AddFrappeCaching(configuration);
        if (principal is not null)
            services.AddScoped(_ => principal());

        return services.BuildServiceProvider(validateScopes: true);
    }

    private sealed record Someone(TenantId? TenantId) : ICurrentPrincipal
    {
        public PrincipalKind Kind => PrincipalKind.User;

        public Actor Actor => Actor.Of(Kind, SubjectId);

        public string? SubjectId => "user-1";

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;
    }

    private sealed record English : ICurrentLocale
    {
        public Locale Locale { get; } = Locale.Create("en").Value;
    }
}
