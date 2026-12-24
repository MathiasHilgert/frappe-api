using System.Text.Json;
using Frappe.Audit.IntegrationTests.Entries;

namespace Frappe.Audit.IntegrationTests.Operators;

[ClassDataSource<AuditApp>(Shared = SharedType.PerTestSession)]
public sealed class InspectTrailTests(AuditApp app)
{
    [Test]
    public async Task Operator_SeesTheWholeEntry_WithTheAddress()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        var widget = await ana.ArchivedAsync("Blue");

        var shown = await app.ShowAsync("show-audit", "--tenant", $"{tenant}", "--action", "widgets.archive_widget");

        var entry = shown.Single();
        await Assert.That(entry.GetProperty("address").GetString()).IsEqualTo("203.0.113.7");
        await Assert
            .That(entry.GetProperty("actor").GetRawText())
            .IsEqualTo("""{"type":"person","id":"ana","name":"ANA"}""");
        await Assert.That(entry.GetProperty("targets")[0].GetProperty("id").GetGuid()).IsEqualTo(widget);
        await Assert
            .That(entry.GetProperty("targets")[0].GetProperty("fields").GetRawText())
            .Contains("\"before\":\"active\",\"after\":\"archived\"");
    }

    /// <summary>The tenant finds that the platform looked, and nobody but the platform finds who and why.</summary>
    [Test]
    public async Task Tenant_IsTold_AndNeitherWhoNorWhy()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync();

        await app.ShowAsync("show-audit", "--tenant", $"{tenant}", "--kind", "change");

        var seen = (await ana.ListAsync("?action=audit.inspect_trail")).Single();
        await Assert
            .That(seen.GetProperty("actor").GetRawText())
            .IsEqualTo("""{"type":"operator","id":null,"name":"Platform support"}""");
        await Assert.That(seen.GetProperty("reason").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(seen.GetRawText()).DoesNotContain("Eva").And.DoesNotContain("Monday");
        var known = (
            await app.ShowAsync("show-audit", "--tenant", $"{tenant}", "--action", "audit.inspect_trail")
        ).Single();
        await Assert.That(known.GetProperty("actor").GetProperty("name").GetString()).IsEqualTo("Eva");
        await Assert.That(known.GetProperty("reason").GetString()).IsEqualTo("Ana called on Monday");
        var told = await app.ScalarAsOwnerAsync<string>(
            $"SELECT payload FROM audit.outbox_messages WHERE tenant_id = '{tenant}' AND subject LIKE '%trail.inspected%' LIMIT 1"
        );
        await Assert.That(told).IsNotNull();
        await Assert.That(told).DoesNotContain("Eva");
    }

    [Test]
    public async Task Operator_SeesOneTenant_AndGoesOnFromAnEntry()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        using var other = Reader.Of(app, await app.NewTenantAsync(), Reader.Everything);
        await ana.AssembleAsync("One");
        await ana.AssembleAsync("Two");
        await other.AssembleAsync("Three");
        string[] asked = ["show-audit", "--tenant", $"{tenant}", "--action", "widgets.assemble_widget", "--limit", "1"];

        var page = await app.ShowAsync(asked);
        var first = page[0];
        var second = (await app.ShowAsync([.. asked, "--after", first.GetProperty("id").GetString()!]))[0];
        var third = await app.ShowAsync([.. asked, "--after", second.GetProperty("id").GetString()!]);

        await Assert.That(NameOf(first)).IsEqualTo("Two");
        await Assert
            .That(page[^1].GetProperty("more").GetString())
            .IsEqualTo($"--after {first.GetProperty("id").GetString()}");
        await Assert.That(NameOf(second)).IsEqualTo("One");
        await Assert.That(third).IsEmpty();
    }

    /// <summary>A list shows a few things of each entry, and how many there were. One entry shows them all.</summary>
    [Test]
    public async Task EntryAskedForByItsId_ShowsEverythingItTouched()
    {
        var tenant = await app.NewTenantAsync();
        var id = Guid.CreateVersion7();
        await app.ExecuteAsOwnerAsync(
            $"""
            WITH entry AS (
              INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type)
              VALUES ('activity', now(), '{id}', 'change', 'success', '{tenant}', 'widgets.archive_widget', '{id}', 'system') RETURNING occurred_at
            )
            INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, tenant_id, type, id)
            SELECT 'activity', occurred_at, '{id}', n, '{tenant}', 'widgets.widget', n::text FROM entry, generate_series(0, 29) AS n
            """
        );

        var inTheList = (
            await app.ShowAsync("show-audit", "--tenant", $"{tenant}", "--action", "widgets.archive_widget")
        ).Single();
        var alone = (await app.ShowAsync("show-audit", "--tenant", $"{tenant}", "--entry", $"{id}")).Single();
        var ofAnother = await app.ShowAsync("show-platform-audit", "--entry", $"{id}");

        await Assert.That(inTheList.GetProperty("targetCount").GetInt32()).IsEqualTo(30);
        await Assert.That(inTheList.GetProperty("targets").GetArrayLength()).IsEqualTo(20);
        await Assert
            .That(alone.GetProperty("targets").EnumerateArray().Select(target => target.GetProperty("id").GetString()!))
            .IsEquivalentTo(Enumerable.Range(0, 30).Select(n => $"{n}"));
        await Assert.That(ofAnother).IsEmpty();
    }

    /// <summary>What is of no tenant is nobody else's to read, and reading it is there too.</summary>
    [Test]
    public async Task WhatIsOfNoTenant_IsShownByACommandOfItsOwn_WhichLeavesAnEntry()
    {
        var tenant = await app.NewTenantAsync();
        var subject = $"user-{Guid.NewGuid():N}";
        using var stranger = app.Http(new() { Subject = subject }, tenant);
        using var refused = await stranger.GetAsync(new Uri("audit-entries", UriKind.Relative));

        var shown = await app.ShowAsync("show-platform-audit", "--actor-type", "person", "--actor-id", subject);
        var ofTheTenant = await app.ShowAsync("show-audit", "--tenant", $"{tenant}");

        await Assert.That(shown.Single().GetProperty("result").GetString()).IsEqualTo("denied");
        await Assert.That(ofTheTenant).IsEmpty();
        var looked = await app.ShowAsync(
            "show-platform-audit",
            "--action",
            "audit.inspect_platform_trail",
            "--limit",
            "1"
        );
        await Assert.That(looked[0].GetProperty("actor").GetProperty("name").GetString()).IsEqualTo("Eva");
    }

    [Test]
    [Arguments("show-audit")]
    [Arguments("show-audit", "--tenant", "somebody")]
    [Arguments("show-audit", "--tenant", "00000000-0000-0000-0000-000000000000")]
    [Arguments("show-audit", "--tenant", "0198a000-0000-7000-8000-000000000001")]
    [Arguments("show-platform-audit", "--from", "2026-12-02", "--to", "2026-12-01")]
    [Arguments("show-platform-audit", "--tenant", "0198a000-0000-7000-8000-000000000001")]
    [Arguments("show-platform-audit", "--acton", "identity.register")]
    [Arguments("show-platform-audit", "--kind", "everything")]
    [Arguments("show-platform-audit", "--actor-id", "ana")]
    [Arguments("show-platform-audit", "--from", "yesterday")]
    [Arguments("show-platform-audit", "--limit", "1001")]
    [Arguments("show-platform-audit", "--entry", "the last one")]
    [Arguments("show-platform-audit", "--after", "0198a000-0000-7000-8000-000000000001")]
    public async Task CommandThatMakesNoSense_ShowsNothing(params string[] args)
    {
        var (exit, lines) = await app.RunAsync(args);

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(lines).IsEmpty();
    }

    /// <summary>What nobody could say that was looked at is not shown.</summary>
    [Test]
    public async Task InspectionThatCannotBeWritten_ShowsNothing()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync();
        await app.ExecuteAsOwnerAsync(
            $"ALTER TABLE audit.inspections ADD CONSTRAINT refuses_one CHECK (tenant_id <> '{tenant}')"
        );

        var (exit, lines) = await app.RunAsync("show-audit", "--tenant", $"{tenant}");

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(lines).IsEmpty();
    }

    private static string? NameOf(JsonElement entry) => entry.GetProperty("targets")[0].GetProperty("name").GetString();
}
