using System.Globalization;
using System.Net;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Who was not let in, and where everything was done from.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class AuditAccessTests(WidgetsApp app)
{
    private const string Android = "Mozilla/5.0 (Linux; Android 16) Chrome/143.0.0.0 Mobile Safari/537.36";

    [Test]
    public async Task Refusal_SaysWhoWantedWhat_InTheTenantTheyWantedItIn()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = From("203.0.113.7", new() { Memberships = [tenant] }, tenant);

        using var refused = await ArchiveAsync(client, id);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        var entry = await EntryAsync($"tenant_id = '{tenant}' AND kind = 'denied'");
        await Assert.That(entry.Told).IsEqualTo("access|denied|denied|widgets|widgets.archive_widget|person|user-1|1|");
        await Assert.That(await app.OriginOfAsync(entry.Id, tenant)).IsEqualTo("203.0.113.7|Chrome, Android");
    }

    [Test]
    public async Task Change_SaysWhereItWasDoneFrom_AndWhatFollowsFromItDoesNot()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = From(
            "2001:db8:1:2:3:4:5:6",
            new() { Memberships = [tenant], Permissions = WidgetsClient.Permissions },
            tenant
        );

        using var archived = await ArchiveAsync(client, id);
        archived.EnsureSuccessStatusCode();
        await FrappeApp.WaitUntilAsync(
            async () => await CountAsync($"tenant_id = '{tenant}' AND actor_type = 'system'") > 0,
            "a subscriber writes its entry"
        );

        var change = await EntryAsync($"tenant_id = '{tenant}' AND action = 'widgets.archive_widget'");
        await Assert.That(change.Told).StartsWith("activity|change|success|");
        await Assert.That(await app.OriginOfAsync(change.Id, tenant)).IsEqualTo("2001:db8:1:2::/64|Chrome, Android");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_origins AS origin JOIN platform.audit_entries AS entry ON entry.id = origin.entry_id WHERE entry.tenant_id = '{tenant}' AND actor_type = 'system'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task Origin_IsEncrypted_AndHasAProofThatOutlivesIt()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = From("203.0.113.7", new() { Memberships = [tenant] }, tenant);

        using var refused = await ArchiveAsync(client, id);

        var entry = await EntryAsync($"tenant_id = '{tenant}' AND kind = 'denied'");
        foreach (var (part, value) in new[] { ("address", "203.0.113.7"), ("device", "Chrome, Android") })
        {
            var row = $"FROM platform.audit_origins WHERE entry_id = '{entry.Id}' AND part = '{part}'";
            await Assert.That(await app.ScalarAsAuditorAsync<string>($"SELECT value {row}")).DoesNotContain(value);
            var proves = await app.ScalarAsAuditorAsync<bool>(
                $"SELECT {part}_proof = sha256((SELECT salt {row}) || convert_to('{value}', 'UTF8')) FROM platform.audit_entries WHERE id = '{entry.Id}'"
            );
            await Assert.That(proves).IsTrue();
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Stranger_IsToldToWhoeverRunsThePlatform_AndNotToTheTenantTheyNamed(bool isPinnedElsewhere)
    {
        var tenant = await app.NewTenantAsync();
        var subject = $"user-{Guid.NewGuid():N}";
        TestSession session = new()
        {
            Subject = subject,
            Pinned = isPinnedElsewhere ? await app.NewTenantAsync() : null,
            Permissions = WidgetsClient.Permissions,
        };
        using var client = From("203.0.113.7", session, tenant);

        using var refused = await ArchiveAsync(client, WidgetId.New());

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var entry = await EntryAsync($"actor_id = '{subject}'");
        await Assert
            .That(entry.Told)
            .IsEqualTo(
                $"access|denied|denied|widgets|widgets.archive_widget|person|{subject}|1|platform.tenant:{tenant}"
            );
        await Assert.That(await CountAsync($"id = '{entry.Id}' AND tenant_id IS NULL")).IsEqualTo(1);
        await Assert.That(await app.OriginOfAsync(entry.Id, tenant: null)).IsEqualTo("203.0.113.7|Chrome, Android");
        await Assert.That(await CountAsync($"tenant_id = '{tenant}'")).IsEqualTo(0);
    }

    [Test]
    public async Task WhoeverHasNoSession_LeavesNothing()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.Http(session: null, tenant);

        using var refused = await ArchiveAsync(client, WidgetId.New());

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await CountAsync($"tenant_id = '{tenant}'")).IsEqualTo(0);
    }

    /// <summary>It listens to the whole process, so it takes turns with the tests that lose entries of their own.</summary>
    [Test]
    [NotInParallel(JobsApp.Key)]
    public async Task RefusalThatCannotBeWritten_IsStillOne_AndIsCountedAsLost()
    {
        var tenant = await app.NewTenantAsync();
        using var lost = new MetricRecorder("frappe.platform.audit.lost", everywhere: true);
        // PostgreSQL takes no text with a zero in it, and only the audit writes the session.
        using var client = From("203.0.113.7", new() { Memberships = [tenant], SessionId = "session\0" }, tenant);

        using var refused = await ArchiveAsync(client, WidgetId.New());

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await CountAsync($"tenant_id = '{tenant}'")).IsEqualTo(0);
        await Assert
            .That(lost.Measurements.Any(one => one.Labels["frappe.audit.kind"] is "denied" && one.Value > 0))
            .IsTrue();
    }

    private static Task<HttpResponseMessage> ArchiveAsync(HttpClient client, WidgetId id) =>
        client.PostAsync(new Uri($"widgets/{id.Value}/archival", UriKind.Relative), content: null);

    private HttpClient From(string address, TestSession session, TenantId tenant)
    {
        var client = app.Http(session, tenant);
        client.DefaultRequestHeaders.Add(ConnectsFrom.Header, address);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
        return client;
    }

    private async Task<(Guid Id, string Told)> EntryAsync(string condition)
    {
        var told = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT concat_ws('|', id, stream, kind, result, module, action, actor_type, actor_id, repeated,
              coalesce((SELECT string_agg(type || ':' || target.id || coalesce(change, ''), ',') FROM platform.audit_targets AS target WHERE entry_id = entry.id), ''))
            FROM platform.audit_entries AS entry WHERE {condition}
            """
        );
        var end = told!.IndexOf('|', StringComparison.Ordinal);
        return (Guid.Parse(told[..end], CultureInfo.InvariantCulture), told[(end + 1)..]);
    }

    private Task<long> CountAsync(string condition) =>
        app.ScalarAsAuditorAsync<long>($"SELECT count(*) FROM platform.audit_entries WHERE {condition}");
}
