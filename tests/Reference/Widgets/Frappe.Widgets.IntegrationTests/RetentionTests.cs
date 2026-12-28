using Frappe.Platform.Scheduling;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What the platform deletes, when, and above all what it keeps.</summary>
[ClassDataSource<RetentionApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class RetentionTests(RetentionApp app)
{
    [Test]
    public async Task Outbox_LosesRowsSevenDaysAfterTheyWerePublished_AndNeverAnUnpublishedOne()
    {
        var tenant = await app.NewTenantAsync();
        async Task InsertAsync(string subject, string published, string error) =>
            await app.ExecuteAsOwnerAsync(
                $"""
                INSERT INTO widgets.outbox_messages
                  (id, tenant_id, subject, source, payload, occurred_at, correlation_id, published_at, error)
                VALUES (gen_random_uuid(), '{tenant}', '{subject}', 'test', 'x', now() - interval '90 days', 'c', {published}, {error})
                """
            );
        await InsertAsync("old", "now() - interval '8 days'", "NULL");
        await InsertAsync("recent", "now() - interval '6 days'", "NULL");
        await InsertAsync("refused", "NULL", "'refused'");
        await InsertAsync("waiting", "NULL", "NULL");
        await InsertAsync("not_due", "now() - interval '8 days'", "NULL");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.outbox_messages SET deliver_at = now() + interval '1 day' WHERE tenant_id = '{tenant}' AND subject = 'not_due'"
        );

        await RunAsync("platform.purge_outbox");

        await Assert
            .That(await ListAsync("subject", "outbox_messages", tenant))
            .IsEqualTo("not_due,recent,refused,waiting");
    }

    [Test]
    public async Task Inbox_AndItsHighWaterMarks_LoseRowsAfterThirtySixDays()
    {
        var tenant = await app.NewTenantAsync();
        foreach (var (name, age) in new[] { ("old", 37), ("recent", 35) })
            await app.ExecuteAsOwnerAsync(
                $"""
                INSERT INTO widgets.inbox_messages (consumer, message_id, tenant_id, processed_at)
                VALUES ('{tenant}', '{name}', '{tenant}', now() - interval '{age} days');
                INSERT INTO widgets.inbox_watermarks (consumer, aggregate_id, message_type, tenant_id, version, updated_at)
                VALUES ('{tenant}', '{name}', 't', '{tenant}', 1, now() - interval '{age} days');
                """
            );

        await RunAsync("platform.purge_inbox");

        await Assert.That(await ListAsync("message_id", "inbox_messages", tenant)).IsEqualTo("recent");
        await Assert.That(await ListAsync("aggregate_id", "inbox_watermarks", tenant)).IsEqualTo("recent");
    }

    [Test]
    public async Task Webhooks_LoseSettledNotificationsAfterSevenDays_AndKeepTheOnesStillWaiting()
    {
        var provider = $"p{Guid.CreateVersion7():N}";
        async Task InsertAsync(string id, int age, string processed, string error) =>
            await app.ExecuteAsOwnerAsync(
                $"""
                INSERT INTO widgets.webhook_inbox (provider, notification_id, received_at, processed_at, error)
                VALUES ('{provider}', '{id}', now() - interval '{age} days', {processed}, {error})
                """
            );
        await InsertAsync("processed", 8, "now()", "NULL");
        await InsertAsync("refused", 8, "NULL", "'unknown_provider'");
        await InsertAsync("recent", 6, "now()", "NULL");
        await InsertAsync("waiting", 90, "NULL", "NULL");

        await RunAsync("platform.purge_webhook_inbox");

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT string_agg(notification_id, ',' ORDER BY notification_id) FROM widgets.webhook_inbox WHERE provider = '{provider}'"
                )
            )
            .IsEqualTo("recent,waiting");
    }

    [Test]
    public async Task IdempotencyKeys_AreDeletedOnceExpired_InEveryTenant_AlsoAClosedOne()
    {
        TenantId[] tenants = [await app.NewTenantAsync(), await app.NewTenantAsync(active: false)];
        foreach (var tenant in tenants)
        foreach (var (key, offset) in new[] { ("expired", "- interval '1 hour'"), ("live", "+ interval '1 hour'") })
            await app.ExecuteAsOwnerAsync(
                $"""
                INSERT INTO platform.idempotency_keys
                  (tenant_id, principal, key, request_hash, holder, status, lease_expires_at, created_at, expires_at)
                VALUES ('{tenant}', 'u', '{key}', 'h', gen_random_uuid(), 'completed', now(), now(), now() {offset})
                """
            );

        await RunAsync("platform.purge_idempotency_keys");

        foreach (var tenant in tenants)
            await Assert
                .That(
                    await app.ScalarAsOwnerAsync<string>(
                        $"SELECT string_agg(key, ',' ORDER BY key) FROM platform.idempotency_keys WHERE tenant_id = '{tenant}'"
                    )
                )
                .IsEqualTo("live");
    }

    private async Task RunAsync(string job)
    {
        var outcome = await app.Launcher.RunAsync(job, TimeProvider.System.GetUtcNow(), CancellationToken.None);
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
    }

    private Task<string?> ListAsync(string column, string table, TenantId tenant) =>
        app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg({column}, ',' ORDER BY {column}) FROM widgets.{table} WHERE tenant_id = '{tenant}'"
        );
}
