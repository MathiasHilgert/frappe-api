using System.Globalization;
using System.Net;
using Frappe.Platform.Scheduling;
using StackExchange.Redis;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What somebody is refused again and again is written a few times, and then told once.</summary>
[ClassDataSource<JobsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class AuditRepetitionTests(JobsApp app)
{
    private const string Tell = "platform.tell_repetitions";

    [Test]
    public async Task SameRefusal_IsWrittenFiveTimes_AndTheRestIsOneEntryThatSaysHowMany()
    {
        var tenant = await TenantAsync();
        using var client = From(tenant, "user-1");
        using var other = From(tenant, "user-2");
        using var together = new SemaphoreSlim(4);

        await Task.WhenAll(
            Enumerable
                .Range(0, 12)
                .Select(async _ =>
                {
                    await together.WaitAsync();
                    await ArchiveAsync(client);
                    together.Release();
                })
        );
        await ArchiveAsync(other);
        var during = await ToldAsync(tenant);
        var early = await app.Launcher.RunAsync(Tell, At(0), CancellationToken.None);
        var whileOpen = await ToldAsync(tenant);

        await EndTheWindowAsync();
        var outcome = await app.Launcher.RunAsync(Tell, At(1), CancellationToken.None);
        var after = await ToldAsync(tenant);
        await app.Launcher.RunAsync(Tell, At(2), CancellationToken.None);

        await Assert.That(during).IsEqualTo("user-1:5x1,user-2:1x1");
        await Assert.That(early).IsEqualTo(JobOutcome.Completed);
        await Assert.That(whileOpen).IsEqualTo(during);
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(after).IsEqualTo("user-1:5x1,user-1:1x7,user-2:1x1");
        await Assert.That(await ToldAsync(tenant)).IsEqualTo(after);
        await Assert.That(await WaitingAsync()).IsEqualTo(0);

        // Whoever reads it is told the same as of the others: who, what, and from where.
        var last = await app.ScalarAsAuditorAsync<Guid>(
            $"SELECT id FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND repeated = 7 AND kind = 'denied' AND result = 'denied' AND action = 'widgets.archive_widget' AND stream = 'access'"
        );
        await Assert.That(await app.OriginOfAsync(last, tenant)).IsEqualTo("203.0.113.7|Chrome, Android");
    }

    [Test]
    public async Task CountTheStoreLost_IsStillTold_AndIsAGapThatIsCounted()
    {
        var tenant = await TenantAsync();
        using var client = From(tenant, "user-1");
        for (var one = 0; one < 9; one++)
            await ArchiveAsync(client);

        // As a store that starts again with nothing.
        await using var valkey = await ConnectAsync();
        foreach (var key in await CountersAsync(valkey))
            await valkey.GetDatabase().KeyDeleteAsync(key);

        await EndTheWindowAsync();
        using var lost = new MetricRecorder("frappe.platform.audit.lost", everywhere: true);
        var outcome = await app.Launcher.RunAsync(Tell, At(20), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(lost.Measurements.Count(one => one.Labels["frappe.audit.kind"] is "denied")).IsEqualTo(1);
        await Assert.That(await ToldAsync(tenant)).IsEqualTo("user-1:6x1");
        await Assert.That(await WaitingAsync()).IsEqualTo(0);
    }

    [Test]
    public async Task OneThatCannotBeWritten_StopsNoOther_AndIsTriedAgainForTwoDays()
    {
        var broken = await TenantAsync();
        var sound = await app.NewTenantAsync();
        // PostgreSQL takes no text with a zero in it, and only the audit writes the session.
        using var first = From(broken, "user-1", "session\0");
        using var second = From(sound, "user-1");
        for (var one = 0; one < 7; one++)
            await ArchiveAsync(first);

        // The broken one is told first.
        await EndTheWindowAsync(TimeSpan.FromHours(47));
        for (var one = 0; one < 7; one++)
            await ArchiveAsync(second);

        await EndTheWindowAsync(TimeSpan.FromDays(1));
        var outcome = await app.Launcher.RunAsync(Tell, At(40), CancellationToken.None);
        var waiting = await WaitingAsync();

        await app.ExecuteAsOwnerAsync("UPDATE platform.audit_tallies SET due_at = due_at - interval '2 hours'");
        using var lost = new MetricRecorder("frappe.platform.audit.lost", everywhere: true);
        var last = await app.Launcher.RunAsync(Tell, At(41), CancellationToken.None);
        var next = await app.Launcher.RunAsync(Tell, At(42), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        await Assert.That(await ToldAsync(sound)).IsEqualTo("user-1:5x1,user-1:1x2");
        await Assert.That(waiting).IsEqualTo(1);
        await Assert.That(last).IsEqualTo(JobOutcome.Failed);
        await Assert.That(lost.Measurements.Count(one => one.Labels["frappe.audit.kind"] is "denied")).IsEqualTo(1);
        await Assert.That(await WaitingAsync()).IsEqualTo(0);
        await Assert.That(next).IsEqualTo(JobOutcome.Completed);
    }

    /// <summary>Somebody was erased between the read and the write: the next run tells it whole, without their name.</summary>
    [Test]
    public async Task OneThatChangedWhileItWasTold_IsToldWholeByTheNextRun_AndIsNoLoss()
    {
        var tenant = await TenantAsync();
        using var client = From(tenant, "user-1");
        for (var one = 0; one < 12; one++)
            await ArchiveAsync(client);

        await EndTheWindowAsync();
        await app.ExecuteAsOwnerAsync(
            """
            CREATE FUNCTION platform.changed_meanwhile() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RETURN NULL; END';
            CREATE TRIGGER changed_meanwhile BEFORE DELETE ON platform.audit_tallies FOR EACH ROW EXECUTE FUNCTION platform.changed_meanwhile();
            """
        );
        using var lost = new MetricRecorder("frappe.platform.audit.lost", everywhere: true);
        await app.Launcher.RunAsync(Tell, At(50), CancellationToken.None);
        var untold = await ToldAsync(tenant);
        await app.ExecuteAsOwnerAsync("DROP FUNCTION platform.changed_meanwhile() CASCADE");
        await app.Launcher.RunAsync(Tell, At(51), CancellationToken.None);

        await Assert.That(untold).IsEqualTo("user-1:5x1");
        await Assert.That(await ToldAsync(tenant)).IsEqualTo("user-1:5x1,user-1:1x7");
        await Assert.That(lost.Measurements).IsEmpty();
    }

    /// <summary>They are asked for a thousand at a time, the oldest first, and each one is tried again for two days.</summary>
    [Test]
    public async Task ManyThatCannotBeRead_KeepNobodyWaiting()
    {
        var tenant = await TenantAsync();
        using var client = From(tenant, "user-1");
        for (var one = 0; one < 7; one++)
            await ArchiveAsync(client);

        await EndTheWindowAsync();
        await app.ExecuteAsOwnerAsync(
            "INSERT INTO platform.audit_tallies (id, kind, note, due_at) SELECT 'unreadable-' || n, 'denied', 'k0:AAAA', now() - interval '1 hour' FROM generate_series(1, 1000) AS n"
        );
        try
        {
            var outcome = await app.Launcher.RunAsync(Tell, At(50), CancellationToken.None);

            await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
            await Assert.That(await ToldAsync(tenant)).IsEqualTo("user-1:5x1,user-1:1x2");
            await Assert.That(await WaitingAsync()).IsEqualTo(1000);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DELETE FROM platform.audit_tallies WHERE id LIKE 'unreadable-%'");
        }
    }

    /// <summary>
    /// An entry that says it is of days ago is taken for one that somebody put there: it is given up, and that is known.
    /// </summary>
    [Test]
    public async Task CountThatIsGoneBecauseNobodyToldItInTime_IsGivenUp()
    {
        var tenant = await TenantAsync();
        using var client = From(tenant, "user-1");
        for (var one = 0; one < 7; one++)
            await ArchiveAsync(client);

        await using var valkey = await ConnectAsync();
        foreach (var key in await CountersAsync(valkey))
            await valkey.GetDatabase().KeyDeleteAsync(key);

        await EndTheWindowAsync(TimeSpan.FromDays(4));
        using var lost = new MetricRecorder("frappe.platform.audit.lost", everywhere: true);
        var outcome = await app.Launcher.RunAsync(Tell, At(55), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        await Assert.That(await ToldAsync(tenant)).IsEqualTo("user-1:5x1");
        await Assert.That(lost.Measurements.Count(one => one.Labels["frappe.audit.kind"] is "denied")).IsEqualTo(1);
        await Assert.That(await WaitingAsync()).IsEqualTo(0);
    }

    [Test]
    public async Task WhatWaitsToBeTold_ShowsNobody()
    {
        var tenant = await TenantAsync();
        using var client = From(tenant, "somebody");
        for (var one = 0; one < 6; one++)
            await ArchiveAsync(client);

        var row = await app.ScalarAsOwnerAsync<string>(
            "SELECT string_agg(row_to_json(tally)::text, ' ') FROM platform.audit_tallies AS tally"
        );
        await using var valkey = await ConnectAsync();
        var keys = await CountersAsync(valkey);

        await Assert.That(keys).IsNotEmpty();
        await Assert.That(row).Contains("denied");
        foreach (var known in (string[])["somebody", "203.0.113.7", "Android", tenant.ToString()])
            await Assert.That($"{row} {string.Join(' ', keys)}").DoesNotContain(known);

        await EndTheWindowAsync();
        await app.Launcher.RunAsync(Tell, At(30), CancellationToken.None);
    }

    private static DateTimeOffset At(int minute) => new(2026, 12, 23, 3, minute, 10, TimeSpan.Zero);

    private static async Task ArchiveAsync(HttpClient client)
    {
        using var refused = await client.PostAsync(
            new Uri($"widgets/{Guid.NewGuid()}/archival", UriKind.Relative),
            content: null
        );
        if (refused.StatusCode != HttpStatusCode.Forbidden)
            throw new InvalidOperationException($"It was answered {refused.StatusCode}.");
    }

    private static async Task<List<RedisKey>> CountersAsync(ConnectionMultiplexer valkey)
    {
        List<RedisKey> keys = [];
        await foreach (var key in valkey.GetServer(valkey.GetEndPoints()[0]).KeysAsync(pattern: "frappe:counters:*"))
            keys.Add(key);

        return keys;
    }

    private HttpClient From(TenantId tenant, string subject, string session = "session-1")
    {
        var client = app.Http(
            new()
            {
                Subject = subject,
                Memberships = [tenant],
                SessionId = session,
            },
            tenant
        );
        client.DefaultRequestHeaders.Add(ConnectsFrom.Header, "203.0.113.7");
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 16) Chrome/143.0.0.0");
        return client;
    }

    private Task<ConnectionMultiplexer> ConnectAsync() =>
        ConnectionMultiplexer.ConnectAsync(app.Settings["Cache:ConnectionString"]!);

    /// <summary>
    /// A tenant, at a moment when the window, which is an hour of the clock, does not end in the middle of the test.
    /// </summary>
    private async Task<TenantId> TenantAsync()
    {
        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(TimeProvider.System.GetUtcNow() is not { Minute: 59, Second: > 20 }),
            "the hour that is about to end is over",
            TimeSpan.FromMinutes(1)
        );
        return await app.NewTenantAsync();
    }

    /// <summary>What was to be told in an hour is to be told now.</summary>
    private Task EndTheWindowAsync(TimeSpan? ago = null) =>
        app.ExecuteAsOwnerAsync(
            string.Create(
                CultureInfo.InvariantCulture,
                $"UPDATE platform.audit_tallies SET due_at = now() - interval '{(ago ?? TimeSpan.Zero).TotalHours} hours' WHERE due_at > now()"
            )
        );

    private Task<long> WaitingAsync() => app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM platform.audit_tallies");

    /// <summary>How many entries of how many times each one has.</summary>
    private Task<string?> ToldAsync(TenantId tenant) =>
        app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(actor_id || ':' || entries || 'x' || repeated, ',' ORDER BY actor_id, repeated)
            FROM (SELECT actor_id, repeated, count(*) AS entries FROM platform.audit_entries WHERE tenant_id = '{tenant}' GROUP BY actor_id, repeated) AS one
            """
        );
}
