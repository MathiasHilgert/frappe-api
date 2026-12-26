using Frappe.Platform.Messaging;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What keeps two relays from publishing the same row, and a row from being nobody's. No relay runs here.</summary>
[ClassDataSource<RetentionApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class OutboxClaimTests(RetentionApp app)
{
    private const string Module = "widgets";

    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private IOutboxStore Outbox => app.Services.GetRequiredService<IOutboxStore>();

    [Test]
    public async Task RelaysThatClaimAtOnce_ShareTheRows_AndEachRowIsOfOne()
    {
        const int rows = 200;
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant, rows);
        using Barrier start = new(8);

        var claims = await Task.WhenAll(
            Enumerable
                .Range(0, start.ParticipantCount)
                .Select(_ =>
                    Task.Run(async () =>
                    {
                        start.SignalAndWait();
                        List<OutboxClaim> mine = [];
                        while (await ClaimAsync(batchSize: 7) is { Messages.Count: > 0 } claim)
                            mine.Add(claim);

                        return mine;
                    })
                )
        );

        var claimed = claims.SelectMany(mine => mine).SelectMany(claim => Of(tenant, claim)).ToList();
        await Assert.That(claimed.Count).IsEqualTo(rows);
        await Assert.That(claimed.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(rows);
    }

    [Test]
    public async Task ClaimedRow_IsOfNobodyElse_UntilTheLeaseIsOver()
    {
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant);

        var first = await ClaimAsync();
        var second = await ClaimAsync();
        await ExpireAsync(tenant);
        var third = await ClaimAsync();

        await Assert.That(Of(tenant, first).Count).IsEqualTo(1);
        await Assert.That(Of(tenant, second)).IsEmpty();
        await Assert.That(Of(tenant, third)).IsEquivalentTo(Of(tenant, first));
    }

    [Test]
    public async Task RelayThatIsLate_ChangesNothingOfTheRelayThatTookOver()
    {
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant);
        var late = await ClaimAsync();
        await ExpireAsync(tenant);
        var current = await ClaimAsync();

        await SettleAsync(late, []);

        await Assert.That(Of(tenant, await ClaimAsync())).IsEmpty();
        await SettleAsync(late, [.. Of(tenant, late).Select(id => new OutboxReceipt(id, "late"))]);
        await SettleAsync(current, [.. Of(tenant, current).Select(id => new OutboxReceipt(id, Refusal: null))]);
        await Assert.That(await StateAsync(tenant)).IsEqualTo("published");
    }

    [Test]
    public async Task RowPublishedByARelayThatSeesNoClaims_StaysPublished()
    {
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant);
        var claim = await ClaimAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.outbox_messages SET published_at = now() WHERE tenant_id = '{tenant}'"
        );

        await SettleAsync(claim, []);

        await Assert.That(await StateAsync(tenant)).IsEqualTo("published");
    }

    [Test]
    public async Task SettledClaim_MarksWhatHasAReceipt_AndGivesTheRestBackAtOnce()
    {
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant, rows: 3);
        var claim = await ClaimAsync();
        var ids = Of(tenant, claim);

        await SettleAsync(claim, [new(ids[0], Refusal: null), new(ids[1], "refused")]);

        await Assert.That(await StateAsync(tenant)).IsEqualTo("published,refused,waiting");
        await Assert.That(Of(tenant, await ClaimAsync())).IsEquivalentTo([ids[2]]);
    }

    /// <summary>Other tests leave rows that wait in the same outbox.</summary>
    private static List<string> Of(TenantId tenant, OutboxClaim claim) =>
        [
            .. claim
                .Messages.Where(message =>
                    string.Equals(message.Headers[MessageHeaders.TenantId], tenant.ToString(), StringComparison.Ordinal)
                )
                .Select(message => message.Id),
        ];

    private ValueTask<OutboxClaim> ClaimAsync(int batchSize = 10_000) =>
        Outbox.ClaimAsync(Module, batchSize, Lease, CancellationToken.None);

    private ValueTask SettleAsync(OutboxClaim claim, OutboxReceipt[] receipts) =>
        Outbox.SettleAsync(Module, claim, receipts, CancellationToken.None);

    private Task WriteAsync(TenantId tenant, int rows = 1) =>
        app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id)
            SELECT gen_random_uuid(), '{tenant}', 'test', 'test', '1', now(), 'c' FROM generate_series(1, {rows})
            """
        );

    private Task ExpireAsync(TenantId tenant) =>
        app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.outbox_messages SET claimed_until = now() - interval '1 second' WHERE tenant_id = '{tenant}'"
        );

    private async Task<string> StateAsync(TenantId tenant) =>
        (
            await app.ScalarAsOwnerAsync<string>(
                $"""
                SELECT string_agg(coalesce(error, CASE WHEN published_at IS NULL THEN 'waiting' ELSE 'published' END), ','
                                  ORDER BY published_at IS NULL, error)
                FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'
                """
            )
        )!;
}
