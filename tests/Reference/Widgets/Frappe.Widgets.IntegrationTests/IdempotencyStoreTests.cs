using System.Security.Cryptography;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A key belongs to the arrival of the request that holds it. One whose lease expired can neither complete nor
/// release what another arrival holds now.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class IdempotencyStoreTests(WidgetsApp app)
{
    private static readonly IdempotentResponse Created = new(
        201,
        new Dictionary<string, string>(StringComparer.Ordinal) { ["Location"] = "/somewhere" },
        "\"body\""u8.ToArray()
    );

    [Test]
    public async Task Release_ByAnArrivalThatLostItsLease_LeavesTheKeyWithItsHolder()
    {
        var (stale, current) = await TakeOverAsync();

        await RunAsync(store => store.ReleaseAsync(stale, CancellationToken.None).AsTask());
        var third = await RunAsync(store => store.ReserveAsync(Arrival(current), CancellationToken.None).AsTask());

        await Assert.That(third.State).IsEqualTo(IdempotencyState.InProgress);
    }

    [Test]
    public async Task Complete_ByAnArrivalThatLostItsLease_StoresNothing()
    {
        var (stale, current) = await TakeOverAsync();

        await RunAsync(store => store.CompleteSeparatelyAsync(stale, Created, CancellationToken.None).AsTask());
        var found = await RunAsync(store => store.FindCompletedAsync(current, CancellationToken.None).AsTask());

        await Assert.That(found).IsNull();
    }

    [Test]
    public async Task Complete_ByTheHolder_IsWhatEveryLaterArrivalIsAnswered()
    {
        var holder = Arrival(tenant: await app.NewTenantAsync());
        await RunAsync(store => store.ReserveAsync(holder, CancellationToken.None).AsTask());

        await RunAsync(store => store.CompleteSeparatelyAsync(holder, Created, CancellationToken.None).AsTask());
        var later = await RunAsync(store => store.ReserveAsync(Arrival(holder), CancellationToken.None).AsTask());

        await Assert.That(later.State).IsEqualTo(IdempotencyState.Completed);
        await Assert.That(later.Response!.StatusCode).IsEqualTo(201);
        await Assert.That(later.Response.Headers["Location"]).IsEqualTo("/somewhere");
        await Assert.That(later.Response.Body.ToArray()).IsEquivalentTo(Created.Body.ToArray());
    }

    /// <summary>What was answered may say where to call somebody, and it is kept for a day.</summary>
    [Test]
    public async Task Answer_IsStoredOnlyAsCiphertext_ThatOpensInNoOtherKey()
    {
        var holder = Arrival(tenant: await app.NewTenantAsync());
        var other = holder with { Key = "key-2", Holder = Guid.CreateVersion7() };
        foreach (var request in new[] { holder, other })
        {
            await RunAsync(store => store.ReserveAsync(request, CancellationToken.None).AsTask());
            await RunAsync(store => store.CompleteSeparatelyAsync(request, Created, CancellationToken.None).AsTask());
        }

        var stored = await app.ScalarAsOwnerAsync<string>(
            $"SELECT encode(response_body, 'escape') FROM platform.idempotency_keys WHERE tenant_id = '{holder.Tenant}' AND key = 'key-1'"
        );
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.idempotency_keys SET response_body = convert_to('{stored}', 'UTF8') WHERE tenant_id = '{holder.Tenant}' AND key = 'key-2'"
        );

        await Assert.That(stored).DoesNotContain("body");
        await Assert
            .That(async () => await RunAsync(store => store.FindCompletedAsync(other, CancellationToken.None).AsTask()))
            .Throws<CryptographicException>();
    }

    [Test]
    public async Task Release_ByTheHolder_LetsTheNextArrivalRun()
    {
        var holder = Arrival(tenant: await app.NewTenantAsync());
        await RunAsync(store => store.ReserveAsync(holder, CancellationToken.None).AsTask());

        await RunAsync(store => store.ReleaseAsync(holder, CancellationToken.None).AsTask());
        var next = await RunAsync(store => store.ReserveAsync(Arrival(holder), CancellationToken.None).AsTask());

        await Assert.That(next.State).IsEqualTo(IdempotencyState.Held);
    }

    private static IdempotencyRequest Arrival(TenantId tenant) =>
        new(tenant, "user-1", "key-1", "hash", Guid.CreateVersion7());

    /// <summary>Another arrival of the same request.</summary>
    private static IdempotencyRequest Arrival(IdempotencyRequest request) =>
        request with
        {
            Holder = Guid.CreateVersion7(),
        };

    /// <summary>One arrival reserves the key, its lease expires, and a second arrival takes it.</summary>
    private async Task<(IdempotencyRequest Stale, IdempotencyRequest Current)> TakeOverAsync()
    {
        var stale = Arrival(tenant: await app.NewTenantAsync());
        var current = Arrival(stale);
        await RunAsync(store => store.ReserveAsync(stale, CancellationToken.None).AsTask());
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.idempotency_keys SET lease_expires_at = now() - interval '1 second' WHERE tenant_id = '{stale.Tenant}'"
        );
        var taken = await RunAsync(store => store.ReserveAsync(current, CancellationToken.None).AsTask());
        await Assert.That(taken.State).IsEqualTo(IdempotencyState.Held);
        return (stale, current);
    }

    private async Task RunAsync(Func<IIdempotencyStore, Task> work)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<IIdempotencyStore>());
    }

    private async Task<T> RunAsync<T>(Func<IIdempotencyStore, Task<T>> work)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<IIdempotencyStore>());
    }
}
