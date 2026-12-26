using System.Net;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Translations.Application.Requests.QueueRequest;
using Frappe.Translations.Contracts;
using Frappe.Translations.Domain.Requests;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.IntegrationTests;

/// <summary>
/// What waits, over real PostgreSQL and NATS. The module waits an hour here, so a request is due when the test says so: it
/// delivers the message the stream is holding.
/// </summary>
[ClassDataSource<TranslationsApp>(Shared = SharedType.PerTestSession), NotInParallel(nameof(RequestTests))]
public sealed class RequestTests(TranslationsApp app)
{
    private const string WakeRequests = "translations.wake_requests";
    private const string Due = "frappe.translations._internal.request.due";
    private const string Told = "frappe.translations.texts.translated.v1";
    private const string Failed = "frappe.translations.texts.failed.v1";

    [After(Test)]
    public void AnswerAgain() => app.DeepL.Answers = null;

    [Test]
    public async Task Request_IsToldLanguageByLanguage_AndNothingOfItStays()
    {
        var tenant = await app.NewTenantAsync();
        var text = Text();
        await QueueAsync(tenant, text, revision: 1);
        var before = await CountAsync(tenant);

        await FireAsync(tenant);

        var told = await EventsAsync(tenant, Told);
        var english = told.Single(one => one.GetProperty("language").GetString() is "en");
        await Assert.That(before).IsEqualTo(1);
        await Assert
            .That(told.Select(one => one.GetProperty("language").GetString()!))
            .IsEquivalentTo(["de", "en", "fr", "it", "pt", "pt-BR"]);
        await Assert.That(english.GetProperty("subject").GetString()).IsEqualTo("samples.sample.name:7");
        await Assert.That(english.GetProperty("texts")[0].GetProperty("text").GetString()).IsEqualTo($"EN-US: {text}");
        await Assert
            .That(english.GetProperty("texts")[0].GetProperty("sourceFingerprint").GetString())
            .IsEqualTo(TranslatedText.FingerprintOf(Locale.Create("es").Value, TranslatableText.Create(text).Value));
        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
        await Assert.That(await CountAsync(tenant, "request_languages")).IsEqualTo(0);
    }

    [Test]
    public async Task ThreeQuickChanges_AreOneTranslation_WhateverTheOrderTheyArriveIn()
    {
        var tenant = await app.NewTenantAsync();
        string[] texts = [Text(), Text(), Text()];
        await QueueAsync(tenant, texts[0], revision: 1);
        await QueueAsync(tenant, texts[2], revision: 3);
        await QueueAsync(tenant, texts[1], revision: 2);

        // Two alarms were set: the one of the first request finds another in its place.
        await FireAsync(tenant);
        await FireAsync(tenant);

        await Assert.That(app.DeepL.CallsOf(texts[0])).IsEmpty();
        await Assert.That(app.DeepL.CallsOf(texts[1])).IsEmpty();
        await Assert.That(app.DeepL.CallsOf(texts[2]).Count).IsEqualTo(6);
        await Assert.That((await EventsAsync(tenant, Told)).Count).IsEqualTo(6);
    }

    [Test]
    public async Task WhileNobodyAnswers_ItWaits_AndIsToldWhenSomebodyDoes()
    {
        var tenant = await app.NewTenantAsync();
        var text = Text();
        app.DeepL.Answers = HttpStatusCode.ServiceUnavailable;
        await QueueAsync(tenant, text, revision: 1, "en");

        await FireAsync(tenant);
        var waiting = await app.ScalarAsOwnerAsync<string>(
            $"SELECT concat_ws(' ', attempts, (SELECT count(*) FROM translations.request_languages l WHERE l.request_id = r.id AND taken_until IS NULL)) FROM translations.requests r WHERE tenant_id = '{tenant}'"
        );
        app.DeepL.Answers = null;
        await FireAsync(tenant);

        await Assert.That(waiting).IsEqualTo("1 1");
        await Assert.That((await EventsAsync(tenant, Told)).Count).IsEqualTo(1);
        await Assert.That(await EventsAsync(tenant, Failed)).IsEmpty();
        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
    }

    [Test]
    public async Task RequestThatWaitsForMoreThanAnHour_IsAPersonsBusiness()
    {
        var tenant = await app.NewTenantAsync();
        app.DeepL.Answers = HttpStatusCode.Forbidden;
        using MetricRecorder stuck = new("frappe.translations.request.stuck", everywhere: true);
        await QueueAsync(tenant, Text(), revision: 1, "en");
        await FireAsync(tenant);
        var soon = stuck.Measurements.Count;
        await app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE translations.requests SET asked_at = now() - interval '61 minutes'"
        );

        await FireAsync(tenant);

        await Assert.That(soon).IsEqualTo(0);
        await Assert.That(stuck.Measurements.Single().Labels["frappe.translations.stuck"]).IsEqualTo("late");
    }

    [Test]
    public async Task AfterItsDay_ItSaysWhichLanguageFailed_AndIsForgotten()
    {
        var tenant = await app.NewTenantAsync();
        app.DeepL.Answers = HttpStatusCode.ServiceUnavailable;
        await QueueAsync(tenant, Text(), revision: 1, "en");
        await app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE translations.requests SET gives_up_at = now() - interval '1 second'"
        );

        await FireAsync(tenant);

        var failed = (await EventsAsync(tenant, Failed)).Single();
        await Assert.That(failed.GetProperty("language").GetString()).IsEqualTo("en");
        await Assert.That(failed.GetProperty("reason").GetString()).IsEqualTo(LanguageTranslation.Unavailable);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
    }

    [Test]
    public async Task WhatWillNeverBe_IsSaidAtOnce_AndHoldsBackNoOther()
    {
        var tenant = await app.NewTenantAsync();
        await QueueAsync(tenant, Text(), revision: 1, "ja", "en");

        await FireAsync(tenant);

        var failed = (await EventsAsync(tenant, Failed)).Single();
        await Assert.That(failed.GetProperty("reason").GetString()).IsEqualTo(LanguageTranslation.NotSupported);
        await Assert.That((await EventsAsync(tenant, Told)).Count).IsEqualTo(1);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
    }

    [Test]
    public async Task WhatAWorkerThatDiedHad_IsNotPaidTwiceAtOnce_AndIsTranslatedLater()
    {
        var tenant = await app.NewTenantAsync();
        var text = Text();
        await QueueAsync(tenant, text, revision: 1, "en");
        await TakenUntilAsync(tenant, "now() + interval '1 hour'");

        await FireAsync(tenant);
        var paid = app.DeepL.CallsOf(text).Count;
        await TakenUntilAsync(tenant, "now() - interval '1 second'");
        await FireAsync(tenant);

        await Assert.That(paid).IsEqualTo(0);
        await Assert.That((await EventsAsync(tenant, Told)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task RequestWhoseAlarmWasLost_IsWokenByTheJob_AndOneThatIsNotLateIsLeft()
    {
        var tenant = await app.NewTenantAsync();
        await QueueAsync(tenant, Text(), revision: 1, "en");
        // A tick is always past when its job runs: one of the future would leave the alarm waiting for it.
        var tick = app.Services.GetRequiredService<TimeProvider>().GetUtcNow().AddMinutes(-5);

        // For a day the platform sends the alarm itself again: a second one would have the request tried twice.
        await MakeLateAsync(tenant, "23 hours");
        await app.Launcher.RunAsync(WakeRequests, tick, CancellationToken.None);
        var notLate = await AlarmsAsync(tenant);
        await MakeLateAsync(tenant, "25 hours");
        await app.Launcher.RunAsync(WakeRequests, tick.AddMinutes(1), CancellationToken.None);
        await app.Launcher.RunAsync(WakeRequests, tick.AddMinutes(2), CancellationToken.None);

        // The new alarm is due at once, and it is one: the request is no longer late when the job looks again.
        await FrappeApp.WaitUntilAsync(async () => await CountAsync(tenant) == 0, "the request is settled");
        await Assert.That(notLate).IsEqualTo(1);
        await Assert.That(await AlarmsAsync(tenant)).IsEqualTo(2);
        await Assert.That((await EventsAsync(tenant, Told)).Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task RequestForNoLanguage_WithdrawsTheOther_WhicheverArrivesFirst(bool isInOrder)
    {
        var tenant = await app.NewTenantAsync();
        var text = Text();
        if (isInOrder)
            await QueueAsync(tenant, text, revision: 1, "en");

        await SendAsync(tenant, text, revision: 2, []);
        if (!isInOrder)
            await QueueAsync(tenant, text, revision: 1, "en");

        while (await CountAsync(tenant) > 0)
            await FireAsync(tenant);

        await Assert.That(app.DeepL.CallsOf(text)).IsEmpty();
        await Assert.That(await EventsAsync(tenant, Told)).IsEmpty();
        await Assert.That(await EventsAsync(tenant, Failed)).IsEmpty();
    }

    [Test]
    public async Task ProviderWithNoRoom_IsAskedAgainSoon_AndItIsNoFailedTry()
    {
        var tenant = await app.NewTenantAsync();
        app.DeepL.Answers = HttpStatusCode.TooManyRequests;
        await QueueAsync(tenant, Text(), revision: 1, "en");

        await FireAsync(tenant);

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT concat_ws(' ', attempts, due_at BETWEEN now() + interval '20 seconds' AND now() + interval '61 seconds') FROM translations.requests WHERE tenant_id = '{tenant}'"
                )
            )
            .IsEqualTo("0 t");
    }

    [Test]
    public async Task RequestOfOneBusiness_TakesNoPlaceOfAnothers()
    {
        var one = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();

        await QueueAsync(one, Text(), revision: 1);
        await QueueAsync(other, Text(), revision: 1);

        await Assert.That(await CountAsync(one)).IsEqualTo(1);
        await Assert.That(await CountAsync(other)).IsEqualTo(1);
    }

    private static string Text() => $"Entrada {Guid.NewGuid():N}";

    private Task MakeLateAsync(TenantId tenant, string late) =>
        app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE translations.requests SET due_at = now() - interval '{late}'"
        );

    private Task QueueAsync(TenantId tenant, string text, long revision, params string[] languages) =>
        SendAsync(
            tenant,
            text,
            revision,
            languages.Length == 0 ? null : [.. languages.Select(tag => Locale.Create(tag).Value)]
        );

    private async Task SendAsync(TenantId tenant, string text, long revision, IReadOnlyList<Locale>? languages)
    {
        SourceText source = new(
            "name",
            TranslatableText.Create(text).Value,
            TextContext.Create("Nombre de un plato", ["Categoría: Entradas"]).Value
        );
        var outcome = await app.SystemFor(tenant)
            .SendAsync<QueueRequest, Result>(
                new(
                    RequestSubject.Create("samples.sample.name:7").Value,
                    new(Guid.CreateVersion7()),
                    new(revision),
                    TextBatch.Create(Locale.Create("es").Value, [source], new(50, 64 * 1024)).Value,
                    languages
                )
            );
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }

    /// <summary>Delivers the first alarm that waits, and waits until it is handled.</summary>
    private async Task FireAsync(TenantId tenant)
    {
        var id = Guid.Empty;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                id = await app.ScalarAsOwnerAsync<Guid>(
                    $"SELECT id FROM translations.outbox_messages o WHERE tenant_id = '{tenant}' AND subject = '{Due}' AND published_at IS NOT NULL AND NOT EXISTS (SELECT 1 FROM translations.inbox_messages i WHERE i.message_id = o.id::text) ORDER BY id LIMIT 1"
                );
                return id != Guid.Empty;
            },
            "the stream holds the alarm"
        );
        await app.Broker.DeliverNowAsync("translations", id);
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM translations.inbox_messages WHERE message_id = '{id:D}'"
                ) == 1,
            "the alarm is handled"
        );
    }

    private async Task<long> AlarmsAsync(TenantId tenant) =>
        await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM translations.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{Due}'"
        );

    private Task TakenUntilAsync(TenantId tenant, string moment) =>
        app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE translations.request_languages SET taken_until = {moment}"
        );

    private async Task<long> CountAsync(TenantId tenant, string table = "requests") =>
        await app.ScalarAsRuntimeAsync<long>(tenant, $"SELECT count(*) FROM translations.{table}");

    private async Task<IReadOnlyList<JsonElement>> EventsAsync(TenantId tenant, string subject)
    {
        var all = await app.ScalarAsOwnerAsync<string>(
            $"SELECT coalesce(json_agg(payload::json), '[]')::text FROM translations.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{subject}'"
        );
        return [.. JsonElement.Parse(all!).EnumerateArray()];
    }
}
