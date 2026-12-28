using System.Net;
using System.Text.Json;
using Frappe.Platform.Http;

namespace Frappe.Widgets.IntegrationTests.Workshops;

/// <summary>
/// A route of no business whose work belongs to one the server found: everything written there, its entry of the audit
/// and its messages are of that business, as if the route had named it.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class FoundTenantTests(WidgetsApp app)
{
    private const string Ana = "ana@frappe.test";

    [Test]
    public async Task Work_IsOfTheBusinessThatWasFound_EvenOneNobodyKnowsYet()
    {
        // Nobody registered it: it is the id of a business that is being born.
        var tenant = Guid.CreateVersion7();
        var (person, workshop) = (Person(), Workshop(tenant));

        using var response = await OpenAsync(person, workshop, contact: Ana);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var widget = await response.Content.ReadFromJsonAsync<Guid>();
        await Assert.That(await TenantOfAsync("widgets.widgets", $"id = '{widget}'")).IsEqualTo(tenant);
        await Assert
            .That(await TenantOfAsync("widgets.outbox_messages", $"aggregate_id = '{widget}' LIMIT 1"))
            .IsEqualTo(tenant);
        var entry = await app.ScalarAsAuditorAsync<string>(
            $"SELECT tenant_id || '|' || actor_id FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND action = 'widgets.open_workshop'"
        );
        await Assert.That(entry).IsEqualTo($"{tenant}|{person.Subject}");

        // What is personal is encrypted for that business, and only it reads it.
        await Assert.That(await OfAnaAsync(new TenantId(tenant))).IsEqualTo($"{widget}|{Ana}");
        await Assert.That(await OfAnaAsync(await app.NewTenantAsync())).IsNull();
        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(new TenantId(tenant), widget)).Length > 0,
            "the subscriber runs in the business of the message"
        );
    }

    [Test]
    public async Task Business_IsAskedForOutsideOfAnyTenant_WithWhoeverCallsAndTheirKey()
    {
        var person = Person();

        using var response = await OpenAsync(person, Workshop(Guid.CreateVersion7()), key: "one-key");

        var asked = app.Workshops.AskedFor(person.Subject).Single();
        await Assert.That(asked).IsEqualTo((Guid.Parse(person.Subject), "one-key", 0));
        await Assert.That(app.Workshops.HandledFor(person.Subject).Single().Key.Value).IsEqualTo("one-key");
    }

    [Test]
    public async Task Handler_TellsTheSameRequestFromAnotherWithItsKey()
    {
        var (person, workshop) = (Person(), Workshop(Guid.CreateVersion7()));

        using var first = await OpenAsync(person, workshop, name: "One", key: "k");
        using var again = await OpenAsync(person, workshop, name: "One", key: "k");
        using var other = await OpenAsync(person, workshop, name: "Two", key: "k");

        var hashes = app.Workshops.HandledFor(person.Subject).Select(run => run.Key.RequestHash).ToList();
        await Assert.That(hashes.Count).IsEqualTo(3);
        await Assert.That(hashes[1]).IsEqualTo(hashes[0]);
        await Assert.That(hashes[2]).IsNotEqualTo(hashes[0]);
        // The key is the module's to keep: the platform repeats no answer and refuses none.
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task RunThatIsTriedAgain_StaysInTheBusinessItFound()
    {
        var person = Person();
        // A new id each time it is asked, as creating a business does.
        var workshop = Guid.CreateVersion7();
        app.Workshops.Set(workshop, () => Guid.CreateVersion7());
        app.Workshops.LoseConnection(person.Subject);

        using var response = await OpenAsync(person, workshop);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var runs = app.Workshops.HandledFor(person.Subject);
        await Assert.That(runs.Count).IsEqualTo(2);
        await Assert.That(runs[1].Tenant).IsEqualTo(runs[0].Tenant);
        await Assert.That(app.Workshops.AskedFor(person.Subject).Count).IsEqualTo(1);
    }

    [Test]
    public async Task ConnectionLostWhileItIsAskedFor_IsTriedAgain()
    {
        var (person, workshop, tries) = (Person(), Guid.CreateVersion7(), 0);
        var tenant = Guid.CreateVersion7();
        app.Workshops.Set(workshop, () =>
            Interlocked.Increment(ref tries) == 1 ? throw new TimeoutException("Lost.") : tenant
        );

        using var response = await OpenAsync(person, workshop);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(app.Workshops.HandledFor(person.Subject).Single().Tenant).IsEqualTo(new TenantId(tenant));
    }

    [Test]
    public async Task RunThatIsRefused_LeavesNothingInTheBusiness()
    {
        var tenant = Guid.CreateVersion7();
        var (person, workshop) = (Person(), Workshop(tenant));
        using var first = await OpenAsync(person, workshop, name: "One");
        var before = await WrittenAsync(tenant);

        using var second = await OpenAsync(person, workshop, name: "One");

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await WrittenAsync(tenant)).IsEqualTo(before);
    }

    [Test]
    [Arguments(null, true)]
    [Arguments(null, false)]
    [Arguments("alice", true)]
    public async Task WhoeverHasNoAccount_Answers401_AndNothingIsAsked(string? subject, bool sendsAKey)
    {
        var workshop = Guid.CreateVersion7();
        var times = 0;
        app.Workshops.Set(workshop, () =>
        {
            times++;
            return Guid.CreateVersion7();
        });

        using var response = await OpenAsync(
            subject is null ? null : new TestSession { Subject = subject },
            workshop,
            key: sendsAKey ? "one-key" : string.Empty
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(times).IsEqualTo(0);
    }

    [Test]
    public async Task BusinessThatIsNotFound_AnswersWhatItsModuleSays_AndNothingRuns()
    {
        var (person, workshop) = (Person(), Guid.CreateVersion7());
        app.Workshops.Set(workshop, () => Error.NotFound("widgets.workshop.not_found", "There is no such workshop."));

        using var response = await OpenAsync(person, workshop);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await CodeAsync(response)).IsEqualTo("widgets.workshop.not_found");
        await Assert.That(app.Workshops.HandledFor(person.Subject)).IsEmpty();
    }

    /// <summary>An empty id is what a query of no rows leaves when nobody looked: it is no business.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task PortThatBreaks_OrFindsNoId_Answers500_AndNothingRuns(bool breaks)
    {
        var (person, workshop) = (Person(), Guid.CreateVersion7());
        app.Workshops.Set(workshop, () => breaks ? throw new InvalidOperationException("It broke.") : Guid.Empty);

        using var response = await OpenAsync(person, workshop);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(app.Workshops.HandledFor(person.Subject)).IsEmpty();
    }

    [Test]
    public async Task SessionPinnedToABusiness_WorksInThatOneAndInNoOther()
    {
        var tenant = Guid.CreateVersion7();
        var workshop = Workshop(tenant);
        var here = Person() with { Pinned = new TenantId(tenant) };
        var elsewhere = Person() with { Pinned = await app.NewTenantAsync() };

        using var allowed = await OpenAsync(here, workshop);
        using var refused = await OpenAsync(elsewhere, workshop);

        await Assert.That(allowed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(app.Workshops.HandledFor(elsewhere.Subject)).IsEmpty();

        // Whoever runs the platform is told, as when a route names the business.
        var told = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id IS NULL AND stream = 'access' AND actor_id = '{elsewhere.Subject}'"
        );
        await Assert.That(told).IsEqualTo(1);
    }

    [Test]
    public async Task WhoeverAsksForNoLanguage_IsServedInTheOneOfTheBusinessThatWasFound()
    {
        var tenant = await app.NewTenantAsync(locale: "es");

        using var response = await OpenAsync(Person(), Workshop(tenant.Value));

        var widget = await response.Content.ReadFromJsonAsync<Guid>();
        var language = await app.ScalarAsOwnerAsync<string>(
            $"SELECT locale FROM widgets.outbox_messages WHERE aggregate_id = '{widget}' LIMIT 1"
        );
        await Assert.That(language).IsEqualTo("es");
    }

    [Test]
    public async Task MissingKey_Answers400_AndNothingIsAsked()
    {
        var person = Person();

        using var response = await OpenAsync(person, Workshop(Guid.CreateVersion7()), key: string.Empty);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await CodeAsync(response)).IsEqualTo(ErrorProblems.InvalidIdempotencyKeyCode);
        await Assert.That(app.Workshops.AskedFor(person.Subject)).IsEmpty();
    }

    private static TestSession Person() => new() { Subject = Guid.CreateVersion7().ToString("D") };

    private static Uri Route(Guid workshop) => new($"v1/workshops/{workshop}", UriKind.Relative);

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    /// <summary>A workshop of that business.</summary>
    private Guid Workshop(Guid tenant)
    {
        var workshop = Guid.CreateVersion7();
        app.Workshops.Set(workshop, () => tenant);
        return workshop;
    }

    private async Task<HttpResponseMessage> OpenAsync(
        TestSession? person,
        Guid workshop,
        string name = "One",
        string contact = Ana,
        string? key = null
    )
    {
        using var client = app.Http(person);
        using var request = new HttpRequestMessage(HttpMethod.Post, Route(workshop));
        request.Content = JsonContent.Create(new { name, contact });
        if (key is not "")
            request.Headers.Add(IdempotencyMetadata.Header, key ?? Guid.NewGuid().ToString("N"));

        return await client.SendAsync(request);
    }

    /// <summary>The widget of the business that Ana answers for, found and read by what is encrypted.</summary>
    private async Task<string?> OfAnaAsync(TenantId tenant)
    {
        string? found = null;
        await app.WidgetsClientFor(tenant)
            .ReadAsync(
                async (services, token) =>
                {
                    var widgets = services.GetRequiredService<IWidgetRepository>();
                    if (await widgets.FindByContactAsync(ContactEmail.Create(Ana).Value, token) is { } widget)
                        found = $"{widget.Id.Value}|{widget.Contact!.Value}";

                    return Result.Success;
                }
            );
        return found;
    }

    private Task<Guid> TenantOfAsync(string table, string where) =>
        app.ScalarAsOwnerAsync<Guid>($"SELECT tenant_id FROM {table} WHERE {where}");

    /// <summary>How many rows of each kind the route left in the business; its subscribers go on by themselves.</summary>
    private async Task<string> WrittenAsync(Guid tenant)
    {
        List<long> counts = [];
        foreach (var table in (string[])["widgets.widgets", "widgets.outbox_messages", "platform.idempotency_keys"])
            counts.Add(
                await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM {table} WHERE tenant_id = '{tenant}'")
            );

        counts.Add(
            await app.ScalarAsAuditorAsync<long>(
                $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND action = 'widgets.open_workshop'"
            )
        );
        return string.Join(',', counts);
    }
}
