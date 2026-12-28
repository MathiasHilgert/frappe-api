using System.Net;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Frappe.Widgets.Application.Calibrations.RunCalibration;
using Frappe.Widgets.Application.Widgets.ArchiveWidget;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Whoever changes something leaves an entry, and nobody had to write it.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class AuditCaptureTests(WidgetsApp app)
{
    [Test]
    public async Task Change_SaysWhoDidWhatToWhat_AndEachFieldBeforeAndAfter()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync("Blue");

        await client.SendAsync<ArchiveWidget, Result>(new(id));

        await Assert
            .That(await EntryAsync(tenant, "widgets.archive_widget"))
            .IsEqualTo($"activity|change|success|widgets|person|user-1|widgets.widget|{id.Value}|Blue|changed");
        await Assert
            .That(await FieldsAsync(tenant, "widgets.archive_widget"))
            .IsEqualTo("""[{"code": "status", "after": "archived", "before": "active"}]""");
    }

    [Test]
    public async Task Creation_KeepsWhatItWasBornWith_AndDeletionWhatItWas()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync("Blue", parts: 1);

        await client.ChangeAsync(
            async (services, token) =>
            {
                var context = services.GetRequiredService<WidgetsDbContext>();
                context.Remove(await context.Widgets.SingleAsync(widget => widget.Id == id, token));
                return Result.Success;
            }
        );

        var changes = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(change, ',' ORDER BY change) FROM platform.audit_targets WHERE id = '{id.Value}'"
        );
        await Assert.That(changes).IsEqualTo("created,deleted");
        foreach (var (change, side) in new[] { ("created", "after"), ("deleted", "before") })
        {
            var fields = await app.ScalarAsAuditorAsync<string>(
                $"SELECT fields::text FROM platform.audit_targets WHERE id = '{id.Value}' AND change = '{change}'"
            );
            await Assert.That(fields).Contains($$"""{"code": "name", "{{side}}": "Blue"}""");
            await Assert.That(fields).Contains($"\"code\": \"parts.quantity\"");
            await Assert.That(fields).Contains($"\"{side}\": 4");
        }
    }

    [Test]
    public async Task ChangeOfAPart_IsOfItsAggregate_AndSaysWhichPart()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync("Blue", parts: 2);
        WidgetPartId? part = null;

        await client.ChangeWidgetAsync(id, widget =>
        {
            part = widget.Parts[1].Id;
            return widget.ChangePartQuantity(widget.Parts[1].Id, Quantity.Create(9).Value);
        });

        var fields = await app.ScalarAsAuditorAsync<string>(
            $"SELECT fields::text FROM platform.audit_targets WHERE id = '{id.Value}' AND change = 'changed'"
        );
        using var read = JsonDocument.Parse(fields!);
        var only = read.RootElement.EnumerateArray().Single();
        await Assert.That(only.GetProperty("code").GetString()).IsEqualTo("parts.quantity");
        await Assert.That(only.GetProperty("part").GetString()).IsEqualTo(part!.Value.Value.ToString("D"));
        await Assert.That(only.GetProperty("before").GetInt32()).IsEqualTo(4);
        await Assert.That(only.GetProperty("after").GetInt32()).IsEqualTo(9);
    }

    [Test]
    public async Task PersonalValue_SaysThatItChanged_AndIsNowhereInTheAudit()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        foreach (var address in (string[])["ada.lovelace@example.com", "grace.hopper@example.com"])
            await client.ChangeWidgetAsync(id, widget => widget.AssignContact(ContactEmail.Create(address).Value));

        var all = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(fields::text, ' ') FROM platform.audit_targets WHERE id = '{id.Value}' AND change = 'changed'"
        );

        await Assert
            .That(all)
            .IsEqualTo("""[{"code": "contact", "hidden": "personal"}] [{"code": "contact", "hidden": "personal"}]""");
    }

    [Test]
    public async Task LongValue_SaysThatItChanged_AndShortOneIsReadAsWhatItIs()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        foreach (var text in (string[])["Señal", new string('x', 1100)])
        {
            var description = TranslatedText.Write(
                Locale.Create("es").Value,
                TranslatableText.Create(text).Value,
                TranslationMode.Manual
            );
            await client.ChangeWidgetAsync(id, widget => widget.Describe(description));
        }

        var fields = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(fields::text, ' ' ORDER BY occurred_at) FROM platform.audit_targets WHERE id = '{id.Value}' AND change = 'changed'"
        );

        await Assert
            .That(fields)
            .IsEqualTo(
                """[{"code": "description", "after": {"mode": "manual", "language": "es", "original": "Señal", "translations": {}}}] [{"code": "description", "hidden": "long"}]"""
            );
    }

    [Test]
    public async Task ChangeAndItsEntry_AreCommittedTogether_OrNeitherIs()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync("Blue");
        // PostgreSQL takes no text with a zero in it, and only the audit writes the session: the change alone is fine.
        TestSession unwritable = new()
        {
            Memberships = [tenant],
            Permissions = WidgetsClient.Permissions,
            SessionId = "session\0",
        };
        using var client = app.Http(unwritable, tenant);

        using var refused = await client.PostAsync(
            new Uri($"widgets/{id.Value}/archival", UriKind.Relative),
            content: null
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        var status = await app.ScalarAsRuntimeAsync<string>(tenant, "SELECT status FROM widgets.widgets");
        await Assert.That(status).IsEqualTo("active");
        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task WorkThatFails_OrThatChangesNothing_LeavesNoEntry()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        await client.ChangeWidgetAsync(id, widget =>
            widget.Archive(DateTimeOffset.UnixEpoch).IsSuccess ? WidgetErrors.NoParts : Result.Success
        );
        await client.ChangeWidgetAsync(id, _ => Result.Success);
        await client.GetAsync(id);

        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task EachUnitOfWorkThatCommits_LeavesOneEntry_OfTheSameOperation()
    {
        var tenant = await app.NewTenantAsync();

        await app.SystemFor(tenant)
            .RunAsync<RunCalibration, ICommandHandler<RunCalibration, Result>, Result>(
                async (services, token) =>
                {
                    var unitOfWork = services.GetRequiredService<IUnitOfWorkScope>();
                    var first = await AddedAsync(Result.Success);
                    var undone = await AddedAsync(WidgetErrors.NoParts);
                    var last = await AddedAsync(Result.Success);
                    return first.IsSuccess && undone.IsFailure ? last : WidgetErrors.NoParts;

                    ValueTask<Result> AddedAsync(Result result) =>
                        unitOfWork.RunAsync(
                            _ =>
                            {
                                Add(services);
                                return ValueTask.FromResult(result);
                            },
                            writesInbox: false,
                            token
                        );
                }
            );

        // What the subscribers of those widgets write is of operations of their own.
        await Assert.That(await CountAsync(tenant)).IsEqualTo(2);
        var operations = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(DISTINCT operation_id) FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND action = 'widgets.run_calibration'"
        );
        var touched = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target ON target.entry_id = entry.id WHERE entry.tenant_id = '{tenant}' AND entry.action = 'widgets.run_calibration'"
        );
        await Assert.That(operations).IsEqualTo(1);
        await Assert.That(touched).IsEqualTo(2);
    }

    [Test]
    public async Task WhatFollowsFromAPerson_IsOfTheSystem_AndSaysWhoStartedIt()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await FrappeApp.WaitUntilAsync(
            async () => await CountAsync(tenant, "actor_type = 'system'") > 0,
            "a subscriber of the widget writes its entry"
        );

        var who = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(DISTINCT concat_ws(':', actor_type, actor_id, initiator_type, initiator_id), ',') FROM platform.audit_entries WHERE tenant_id = '{tenant}'"
        );
        await Assert.That(who).IsEqualTo("person:user-1,system:person:user-1");
        await Assert.That(id.Value).IsNotEqualTo(Guid.Empty);
    }

    [Test]
    public async Task ReasonAndName_AreKeptEncrypted_WithAProofThatOutlivesThem()
    {
        var tenant = await app.NewTenantAsync();
        await app.WidgetsClientFor(tenant)
            .ChangeAsync(
                (services, _) =>
                {
                    services.GetRequiredService<IAuditNote>().Because("Ada asked for it");
                    Add(services);
                    return ValueTask.FromResult(Result.Success);
                }
            );

        var row = await app.ScalarAsAuditorAsync<string>(
            $"SELECT row_to_json(one)::text FROM platform.audit_entries AS one WHERE tenant_id = '{tenant}' AND actor_type = 'person'"
        );

        await Assert.That(row).DoesNotContain("Ada");
        await Assert.That(row).DoesNotContain("\"reason\":null");
        await Assert.That(row).DoesNotContain("\"reason_salt\":null");
        await Assert.That(row).DoesNotContain("\"reason_proof\":null");
    }

    [Test]
    public async Task ManyRowsAtOnce_AreNamed_AndOnlyTheOnesThatWereThere()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var ids = new List<WidgetId>();
        for (var one = 0; one < 3; one++)
            ids.Add(await client.AssembleAsync($"W{one}"));

        using var start = new Barrier(2);
        var counts = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => Task.Run(() => ArchiveAllAsync(client, start)))
        );

        await Assert.That(counts.Order()).IsEquivalentTo([0, 3]);
        var told = await app.ScalarAsAuditorAsync<string>(
            $$"""
            SELECT string_agg(id, ',' ORDER BY id) || ' ' || min(fields::text) FROM platform.audit_targets
            WHERE tenant_id = '{{tenant}}' AND change = 'changed'
            """
        );
        await Assert
            .That(told)
            .IsEqualTo(
                string.Join(',', ids.Select(id => id.Value.ToString("D")).Order(StringComparer.Ordinal))
                    + """ [{"code": "status", "after": "archived", "before": "active"}]"""
            );
    }

    [Test]
    public async Task RowsChangedAtOnce_MoveTheirVersion_AndSayWhoAndWhen()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        await client.AssembleAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.widgets SET modified_by = 'before', modified_at = '2020-01-01' WHERE tenant_id = '{tenant}'"
        );

        using var start = new Barrier(1);
        await ArchiveAllAsync(client, start);

        var row = await app.ScalarAsRuntimeAsync<string>(
            tenant,
            "SELECT concat_ws(' ', status, version, modified_by, modified_at > now() - interval '1 hour') FROM widgets.widgets"
        );
        await Assert.That(row).IsEqualTo("archived 2 user-1 t");
    }

    /// <summary>However many are asked for, what had the value already did not change.</summary>
    [Test]
    [Arguments(999)]
    [Arguments(1000)]
    public async Task RowsThatHadTheValueAlready_AreNeitherNamedNorCounted(int archived)
    {
        var tenant = await app.NewTenantAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.widgets (id, name, status, calibration, tenant_id, version, created_at, created_by, modified_at, modified_by)
            SELECT gen_random_uuid(), 'W' || n, CASE n WHEN 0 THEN 'active' ELSE 'archived' END, 'none', '{tenant}', 1, now(), 'system', now(), 'system' FROM generate_series(0, {archived}) AS n
            """
        );

        await app.WidgetsClientFor(tenant)
            .ChangeAsync(
                async (services, token) =>
                {
                    var context = services.GetRequiredService<WidgetsDbContext>();
                    await context.UpdateAuditedAsync(
                        context.Widgets,
                        widget => widget.Id,
                        widget => widget.Status,
                        WidgetStatus.Archived,
                        "every widget",
                        token
                    );
                    return Result.Success;
                }
            );

        var told = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(change || ' ' || fields::text, ',') FROM platform.audit_targets WHERE tenant_id = '{tenant}'"
        );
        await Assert.That(told).IsEqualTo("""changed [{"code": "status", "after": "archived", "before": "active"}]""");
    }

    [Test]
    public async Task TooManyRowsToName_AreCounted()
    {
        var tenant = await app.NewTenantAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.widgets (id, name, status, calibration, tenant_id, version, created_at, created_by, modified_at, modified_by)
            SELECT gen_random_uuid(), 'W' || n, 'active', 'none', '{tenant}', 1, now(), 'system', now(), 'system' FROM generate_series(1, 1001) AS n
            """
        );

        await app.WidgetsClientFor(tenant)
            .ChangeAsync(
                async (services, token) =>
                {
                    var context = services.GetRequiredService<WidgetsDbContext>();
                    await context.DeleteAuditedAsync(context.Widgets, widget => widget.Id, "every widget", token);
                    return Result.Success;
                }
            );

        var told = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(id || ' ' || change || ' ' || fields::text, ',') FROM platform.audit_targets WHERE tenant_id = '{tenant}'"
        );
        await Assert
            .That(told)
            .IsEqualTo("""* deleted [{"code": "count", "after": 1001}, {"code": "which", "after": "every widget"}]""");
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(0);
    }

    private static async Task<int> ArchiveAllAsync(FrappeClient client, Barrier start)
    {
        var archived = 0;
        await client.ChangeAsync(
            async (services, token) =>
            {
                var context = services.GetRequiredService<WidgetsDbContext>();
                start.SignalAndWait(token);
                archived = await context.UpdateAuditedAsync(
                    context.Widgets.Where(widget => widget.Status == WidgetStatus.Active),
                    widget => widget.Id,
                    widget => widget.Status,
                    WidgetStatus.Archived,
                    "active widgets",
                    token
                );
                return Result.Success;
            }
        );
        return archived;
    }

    private static void Add(IServiceProvider services)
    {
        var part = new WidgetPartDraft(WidgetName.Create("Bolt").Value, Quantity.Create(1).Value);
        var name = WidgetName.Create($"W{Guid.NewGuid():N}").Value;
        services
            .GetRequiredService<IWidgetRepository>()
            .Add(Widget.Assemble(name, [part], DateTimeOffset.UnixEpoch).Value);
    }

    private Task<string?> EntryAsync(TenantId tenant, string action) =>
        app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT concat_ws('|', entry.stream, kind, result, module, actor_type, actor_id, target.type, target.id, target.name, target.change)
            FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target ON target.entry_id = entry.id
            WHERE entry.tenant_id = '{tenant}' AND action = '{action}'
            """
        );

    private Task<string?> FieldsAsync(TenantId tenant, string action) =>
        app.ScalarAsAuditorAsync<string>(
            $"SELECT fields::text FROM platform.audit_targets WHERE entry_id = (SELECT id FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND action = '{action}')"
        );

    private Task<long> CountAsync(
        TenantId tenant,
        string condition = "actor_type = 'person' OR module = 'widgets' AND action = 'widgets.run_calibration'"
    ) =>
        app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND ({condition})"
        );
}
