using System.Net;
using System.Text.Json;

namespace Frappe.Audit.IntegrationTests.Entries;

[ClassDataSource<AuditApp>(Shared = SharedType.PerTestSession)]
public sealed class GetAuditEntryTests(AuditApp app)
{
    [Test]
    public async Task Entry_IsTheOneOfTheList_AndOpeningItSaysWhichOneWasOpened()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.ArchivedAsync();
        var listed = (await ana.ListAsync("?action=widgets.archive_widget")).Single();
        var id = listed.GetProperty("id").GetGuid();

        using var answer = await GetAsync(ana, id);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var entry = await answer.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(entry.GetRawText()).IsEqualTo(listed.GetRawText());
        var opened = (await ana.ListAsync("?action=audit.get_audit_entry")).Single();
        await Assert.That(opened.GetProperty("kind").GetString()).IsEqualTo("read");
        await Assert
            .That(opened.GetProperty("targets")[0].GetProperty("type").GetRawText())
            .IsEqualTo("""{"code":"audit.entry","text":"Entry of the audit"}""");
        await Assert.That(opened.GetProperty("targets")[0].GetProperty("id").GetGuid()).IsEqualTo(id);
    }

    /// <summary>What a repetition is told with began before the moment it is told at.</summary>
    [Test]
    public async Task Entry_OfARepetition_IsFoundByItsIdToo()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        var began = TimeProvider.System.GetUtcNow().AddMinutes(-50);
        var id = Guid.CreateVersion7(began);
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, repeated)
            VALUES ('access', now(), '{id}', 'denied', 'denied', '{tenant}', 'widgets.archive_widget', '{id}', 'person', 35)
            """
        );

        using var answer = await GetAsync(ana, id);

        var entry = await answer.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(entry.GetProperty("repeated").GetInt32()).IsEqualTo(35);
    }

    [Test]
    public async Task EntryTheCallerMayNotSee_IsAnsweredAsOneThatIsNotThere()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        using var eva = Reader.Of(app, tenant, [Reader.View, Reader.ViewChanges], "eva");
        using var elsewhere = Reader.Of(app, await app.NewTenantAsync(), Reader.Everything);
        await ana.AssembleAsync();
        await ana.ListAsync();
        var change = (await ana.ListAsync("?kind=change"))[0].GetProperty("id").GetGuid();
        var read = (await ana.ListAsync("?kind=read"))[0].GetProperty("id").GetGuid();

        using var access = await GetAsync(eva, read);
        using var foreign = await GetAsync(elsewhere, change);
        using var missing = await GetAsync(ana, Guid.CreateVersion7());
        using var madeUp = await GetAsync(ana, Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"));

        foreach (var answer in new[] { access, foreign, missing, madeUp })
        {
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
            await Assert.That(await answer.Content.ReadAsStringAsync()).Contains("audit.entry.not_found");
        }
    }

    private static Task<HttpResponseMessage> GetAsync(Reader reader, Guid id) =>
        reader.Client.GetAsync(new Uri($"audit-entries/{id}", UriKind.Relative));
}
