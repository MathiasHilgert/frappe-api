using System.Net;
using System.Text.Json;
using Frappe.Platform.Testing;

namespace Frappe.Audit.IntegrationTests.Entries;

[ClassDataSource<AuditApp>(Shared = SharedType.PerTestSession)]
public sealed class ListAuditEntriesTests(AuditApp app)
{
    [Test]
    public async Task Change_SaysWhoDidWhatToWhat_WithEachFieldBeforeAndAfter_AndNeverTheAddress()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        var widget = await ana.ArchivedAsync("Blue");

        var entry = (await ana.ListAsync("?action=widgets.archive_widget")).Single();

        await Assert.That(entry.GetProperty("kind").GetString()).IsEqualTo("change");
        await Assert.That(entry.GetProperty("result").GetString()).IsEqualTo("success");
        await Assert
            .That(entry.GetProperty("actor").GetRawText())
            .IsEqualTo("""{"type":"person","id":"ana","name":"ANA"}""");
        await Assert.That(entry.GetProperty("initiator").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(entry.GetProperty("device").GetString()).IsEqualTo("Chrome, Android");
        await Assert.That(entry.GetProperty("repeated").GetInt32()).IsEqualTo(1);
        await Assert.That(entry.GetProperty("targetCount").GetInt32()).IsEqualTo(1);
        await Assert
            .That(entry.GetProperty("targets")[0].GetRawText())
            .IsEqualTo(
                $$"""
                {"type":{"code":"widgets.widget","text":"Widget"},"id":"{{widget}}","name":"Blue","change":"changed","fields":[{"code":"status","text":"Status","part":null,"hidden":false,"before":"active","after":"archived"}]}
                """
            );
        await Assert.That(entry.GetRawText()).DoesNotContain("203.0.113");
    }

    [Test]
    [Arguments("en", "Archive a widget", "Status")]
    [Arguments("es-AR", "Archivar un widget", "Estado")]
    public async Task Texts_AreInTheLanguageOfWhoeverAsks(string language, string action, string field)
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.ArchivedAsync();
        ana.Client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var entry = (await ana.ListAsync("?action=widgets.archive_widget")).Single();

        await Assert.That(entry.GetProperty("action").GetProperty("text").GetString()).IsEqualTo(action);
        await Assert
            .That(entry.GetProperty("targets")[0].GetProperty("fields")[0].GetProperty("text").GetString())
            .IsEqualTo(field);
    }

    /// <summary>Nobody goes around the permissions of a module by reading the audit.</summary>
    [Test]
    [Arguments(Reader.View, null)]
    [Arguments(Reader.View, Reader.ViewWidgets)]
    [Arguments(Reader.View, Reader.ViewChanges)]
    public async Task Values_NeedBothPermissions_AndWithoutThemTheEntryIsThereAllTheSame(string one, string? other)
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, other is null ? [one] : [one, other]);
        await ana.ArchivedAsync();

        var entries = await ana.ListAsync();

        var fields = entries
            .SelectMany(entry => entry.GetProperty("targets").EnumerateArray())
            .SelectMany(target => target.GetProperty("fields").EnumerateArray())
            .ToList();
        await Assert.That(await ana.ActionsAsync("?actorId=ana&actorType=person")).Contains("widgets.archive_widget");
        await Assert.That(fields).IsNotEmpty();
        // Its name is there for whoever could see the widget by other means.
        var names = entries
            .SelectMany(entry => entry.GetProperty("targets").EnumerateArray())
            .Where(target => target.GetProperty("type").GetProperty("code").GetString() is "widgets.widget")
            .Select(target => target.GetProperty("name").GetString())
            .Distinct(StringComparer.Ordinal);
        await Assert.That(names).IsEquivalentTo(new[] { other is Reader.ViewWidgets ? "Blue" : null });
        await Assert
            .That(
                fields.All(field =>
                    field.GetProperty("hidden").GetBoolean()
                    && field.GetProperty("before").ValueKind == JsonValueKind.Null
                    && field.GetProperty("after").ValueKind == JsonValueKind.Null
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Accesses_AreShownOnlyToWhoeverMaySeeThem_AndAskingForThemIsARefusal()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        using var eva = Reader.Of(app, tenant, [Reader.View], "eva");
        await ana.AssembleAsync();
        using (var refused = await eva.AskAsync("?kind=denied"))
        {
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
            await Assert
                .That(await refused.Content.ReadAsStringAsync())
                .Contains("\"code\":\"audit.entry.access_not_allowed\"");
        }

        using var failures = await eva.AskAsync("?result=failure");
        var seen = await eva.ListAsync();
        var denied = await ana.ListAsync("?kind=denied");

        await Assert.That(failures.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(seen).IsNotEmpty();
        await Assert
            .That(seen.Select(entry => entry.GetProperty("kind").GetString()!).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(["change"]);
        await Assert.That(denied.Count).IsEqualTo(2);
        await Assert
            .That(denied[0].GetProperty("action").GetProperty("code").GetString())
            .IsEqualTo("audit.list_audit_entries");
        await Assert.That(denied[0].GetProperty("actor").GetProperty("id").GetString()).IsEqualTo("eva");
    }

    [Test]
    public async Task WhatFollows_SaysThatTheSystemDidIt_AndWhoStartedIt()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync();
        await FrappeApp.WaitUntilAsync(
            async () => (await ana.ListAsync("?actorType=system")).Count > 0,
            "a subscriber writes its entry"
        );

        var entry = (await ana.ListAsync("?actorType=system"))[0];

        await Assert
            .That(entry.GetProperty("actor").GetRawText())
            .IsEqualTo("""{"type":"system","id":null,"name":"The system"}""");
        await Assert
            .That(entry.GetProperty("initiator").GetRawText())
            .IsEqualTo("""{"type":"person","id":"ana","name":"ANA"}""");
        // Whoever looks for what Ana did finds what followed from it too.
        var hers = await ana.ListAsync("?actorType=person&actorId=ana&kind=change");
        await Assert
            .That(hers.Select(one => one.GetProperty("actor").GetProperty("type").GetString()))
            .Contains("system");
    }

    [Test]
    public async Task Filter_LeavesOnlyWhatItSays()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        using var eva = Reader.Of(app, tenant, Reader.Everything, "eva");
        var blue = await ana.ArchivedAsync("Blue");
        await eva.AssembleAsync("Red");
        var archived = (await ana.ListAsync("?action=widgets.archive_widget")).Single();
        var at = Uri.EscapeDataString(archived.GetProperty("occurredAt").GetString()!);
        var operation = archived.GetProperty("operationId").GetString();

        await Assert
            .That(await ana.ActionsAsync($"?targetType=widgets.widget&targetId={blue}"))
            .IsEquivalentTo(["widgets.archive_widget", "widgets.assemble_widget"]);
        await Assert
            .That(await ana.ActionsAsync("?targetType=widgets.widget&actorType=person&actorId=eva"))
            .IsEquivalentTo(["widgets.assemble_widget"]);
        await Assert
            .That(await ana.ActionsAsync($"?operationId={operation}"))
            .IsEquivalentTo(["widgets.archive_widget"]);
        await Assert
            .That(await ana.ActionsAsync($"?from={at}&actorType=person&actorId=ana&kind=change"))
            .Contains("widgets.archive_widget");
        await Assert.That(await ana.ActionsAsync($"?to={at}")).DoesNotContain("widgets.archive_widget");
        await Assert.That(await ana.ActionsAsync("?kind=session")).IsEmpty();
        await Assert.That(await ana.ActionsAsync("?targetType=widgets.widget&targetId=none")).IsEmpty();
    }

    /// <summary>It is a moment in UTC, wherever the server is.</summary>
    [Test]
    public async Task MomentWithNoOffset_IsInUtc()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync();
        var now = TimeProvider.System.GetUtcNow();

        var soon = await ana.ActionsAsync($"?kind=change&from={now.AddMinutes(-5):yyyy-MM-ddTHH:mm:ss}");
        var late = await ana.ActionsAsync($"?kind=change&from={now.AddMinutes(5):yyyy-MM-ddTHH:mm:ss}");

        await Assert.That(soon).Contains("widgets.assemble_widget");
        await Assert.That(late).IsEmpty();
    }

    [Test]
    [Arguments("?actorId=ana", "actorType")]
    [Arguments("?targetId=1", "targetType")]
    [Arguments("?kind=everything", "kind")]
    [Arguments("?result=Success", "result")]
    [Arguments("?action=", "action")]
    [Arguments("?action=a%00b", "action")]
    [Arguments("?limit=0", "limit")]
    [Arguments("?cursor=AAAA", "cursor")]
    [Arguments("?from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z", "to")]
    public async Task FilterThatMakesNoSense_IsRefused_AndNamed(string query, string field)
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);

        using var refused = await ana.AskAsync(query);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains($"\"field\":\"{field}\"");
    }

    [Test]
    public async Task Pages_GoFromTheNewest_WithNothingTwiceAndNothingMissing_AndAreOneReading()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        for (var made = 0; made < 5; made++)
            await ana.AssembleAsync($"Widget {made}");

        const string Query = "?action=widgets.assemble_widget&limit=2";
        List<string> names = [];
        List<int> sizes = [];
        string? cursor = null;
        do
        {
            var page = await ana.PageAsync(cursor is null ? Query : $"{Query}&cursor={cursor}");
            var items = page.GetProperty("items").EnumerateArray().ToList();
            sizes.Add(items.Count);
            names.AddRange(items.Select(item => item.GetProperty("targets")[0].GetProperty("name").GetString()!));
            cursor = page.GetProperty("nextCursor").GetString();
        } while (cursor is not null);

        await Assert.That(string.Join(',', sizes)).IsEqualTo("2,2,1");
        await Assert.That(string.Join(',', names)).IsEqualTo("Widget 4,Widget 3,Widget 2,Widget 1,Widget 0");
        await Assert.That(await ReadingsAsync(tenant)).IsEqualTo(1);
    }

    /// <summary>A transaction writes several things in one microsecond, and a repetition has an id older than its moment.</summary>
    [Test]
    public async Task Pages_OfTheSameMoment_LoseNothing_AlsoWhenTheirLastEntryIsGone()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await WriteAsync(tenant, "generate_series(1, 6) AS n", "now()", "uuidv7(-(n * interval '7 minutes'))");
        await WriteAsync(tenant, "generate_series(1, 2) AS n", "now() - interval '20 minutes'", "uuidv7()");

        List<string> seen = [];
        string? cursor = null;
        do
        {
            var page = await ana.PageAsync(
                $"?kind=denied&limit=1{(cursor is null ? string.Empty : $"&cursor={cursor}")}"
            );
            var id = page.GetProperty("items")[0].GetProperty("id").GetString()!;
            seen.Add(id);
            cursor = page.GetProperty("nextCursor").GetString();
            await app.ExecuteAsOwnerAsync($"DELETE FROM platform.audit_entries WHERE id = '{id}'");
        } while (cursor is not null);

        await Assert.That(seen.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(8);
    }

    /// <summary>Who starts something and who does it may be two of the same kind, such as two terminals.</summary>
    [Test]
    public async Task Entry_OfTwoActorsOfOneKind_IsFoundOnce()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await WriteAsync(tenant, "generate_series(1, 1) AS n", "now()", "uuidv7()", initiator: "eva");

        await Assert.That((await ana.ListAsync("?actorType=person&kind=denied")).Count).IsEqualTo(1);
        await Assert.That((await ana.ListAsync("?actorType=person&actorId=eva&kind=denied")).Count).IsEqualTo(1);
        await Assert.That((await ana.ListAsync("?actorType=person&actorId=terminal&kind=denied")).Count).IsEqualTo(1);
    }

    /// <summary>A bulk change touches a thousand things, and a list shows the first ones.</summary>
    [Test]
    [Arguments("?targetType=widgets.calibration")]
    [Arguments("?targetType=widgets.calibration&targetId=26")]
    public async Task Entry_OfManyThings_ShowsTheFirstOnes_AndTheOneItWasFoundBy(string query)
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await WriteAsync(tenant, "generate_series(1, 1) AS n", "now()", "uuidv7()");
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, tenant_id, type, id)
            SELECT stream, occurred_at, entry.id, n - 1, tenant_id, CASE WHEN n > 25 THEN 'widgets.calibration' ELSE 'widgets.widget' END, n::text
            FROM platform.audit_entries AS entry, generate_series(1, 30) AS n WHERE tenant_id = '{tenant}' AND kind = 'denied'
            """
        );

        var entry = (await ana.ListAsync(query)).Single();

        var shown = entry
            .GetProperty("targets")
            .EnumerateArray()
            .Select(target => target.GetProperty("id").GetString()!);
        await Assert.That(string.Join(',', shown)).IsEqualTo($"{string.Join(',', Enumerable.Range(1, 20))},26");
        await Assert.That(entry.GetProperty("targetCount").GetInt32()).IsEqualTo(30);
    }

    /// <summary>A page is not recorded, so one that could be made up would be a way to read it all and leave nothing.</summary>
    [Test]
    public async Task Cursor_IsGoodOnlyForItsList_ItsPersonAndItsTenant()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        using var eva = Reader.Of(app, tenant, Reader.Everything, "eva");
        using var elsewhere = Reader.Of(app, await app.NewTenantAsync(), Reader.Everything);
        await ana.ArchivedAsync();
        var cursor = (await ana.PageAsync("?limit=1")).GetProperty("nextCursor").GetString();

        using var good = await ana.AskAsync($"?limit=1&cursor={cursor}");
        using var ofAnotherList = await ana.AskAsync($"?limit=1&kind=change&cursor={cursor}");
        using var ofSomebodyElse = await eva.AskAsync($"?limit=1&cursor={cursor}");
        using var ofAnotherTenant = await elsewhere.AskAsync($"?limit=1&cursor={cursor}");

        await Assert.That(good.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(ofAnotherList.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(ofSomebodyElse.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(ofAnotherTenant.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Tenant_ReadsNothingOfAnother()
    {
        using var ana = Reader.Of(app, await app.NewTenantAsync(), Reader.Everything);
        using var other = Reader.Of(app, await app.NewTenantAsync(), Reader.Everything, "eva");
        var widget = await ana.AssembleAsync();

        await Assert.That(await other.ListAsync($"?targetType=widgets.widget&targetId={widget}")).IsEmpty();
        await Assert.That(await other.ListAsync("?kind=change")).IsEmpty();
    }

    [Test]
    public async Task WhoeverIsErased_LeavesWhatTheyDid_AndNoName()
    {
        var tenant = await app.NewTenantAsync();
        var subject = $"user-{Guid.NewGuid():N}";
        using var gone = Reader.Of(app, tenant, Reader.Everything, subject);
        await gone.AssembleAsync();

        await app.ScalarAsAuditorAsync<long>($"SELECT platform.audit_erase_actor('person', '{subject}')");

        var entry = (await gone.ListAsync("?action=widgets.assemble_widget")).Single();
        await Assert
            .That(entry.GetProperty("actor").GetRawText())
            .IsEqualTo($$"""{"type":"person","id":"{{subject}}","name":null}""");
        await Assert.That(entry.GetProperty("device").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    /// <summary>One value no key reads would otherwise close the whole history of a tenant.</summary>
    [Test]
    public async Task NameNobodyCanRead_IsShownAsNone_AndTheRestIsAsGoodAsBefore()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_entries SET actor_name = 'k9:AAAA' WHERE tenant_id = '{tenant}'"
        );

        var entry = (await ana.ListAsync("?action=widgets.assemble_widget")).Single();

        await Assert.That(entry.GetProperty("actor").GetProperty("name").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(entry.GetProperty("targets")[0].GetProperty("name").GetString()).IsEqualTo("Blue");
    }

    [Test]
    public async Task WithoutASession_OrThePermission_NothingIsRead()
    {
        var tenant = await app.NewTenantAsync();
        using var nobody = app.Http(session: null, tenant);
        using var worker = Reader.Of(app, tenant, []);

        using var unknown = await nobody.GetAsync(new Uri("audit-entries", UriKind.Relative));
        using var refused = await worker.AskAsync();

        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    /// <summary>Refusals nobody made, at the moment and with the id a test needs.</summary>
    private Task WriteAsync(
        Platform.Application.Abstractions.Tenancy.TenantId tenant,
        string rows,
        string at,
        string id,
        string? initiator = null
    ) =>
        app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, actor_id, initiator_type, initiator_id)
            SELECT 'access', {at}, {id}, 'denied', 'denied', '{tenant}', 'widgets.archive_widget', uuidv7(), 'person', 'terminal',
              {(initiator is null ? "NULL, NULL" : $"'person', '{initiator}'")} FROM {rows}
            """
        );

    private Task<long> ReadingsAsync(Platform.Application.Abstractions.Tenancy.TenantId tenant) =>
        app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND kind = 'read'"
        );
}
