using System.Net;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Statements;

/// <summary>What each route of the owners asks the database, once for each thing it says.</summary>
[ClassDataSource<CrowdedApp>(Shared = SharedType.PerClass)]
public sealed class OwnerStatementTests(CrowdedApp app)
{
    [Test]
    [Arguments("v1/businesses/{0}/owners")]
    [Arguments("v1/businesses/{0}/owner-invitations")]
    [Arguments("v1/me/owner-invitations")]
    public async Task Looking_AsksOnce(string path)
    {
        var (juana, business) = await NewOwnerAsync();
        await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        using var client = app.Person(juana);
        using var recorder = new StatementRecorder();

        await client.JsonAsync(path.Replace("{0}", business.ToString("D"), StringComparison.Ordinal));

        await AssertAsksAsync(recorder, times: 1);
    }

    [Test]
    public async Task OpeningALink_AsksOnce_AndOneNobodyMadeAsksNothing()
    {
        var (juana, business) = await NewOwnerAsync();
        var address = KnownPeople.NewAddress();
        await app.InvitedAsync(juana, business, address);
        var token = OwnerSteps.TokenOf(await app.MailAsync(address, "Juana te invitó a La Esquina"));
        using var nobody = app.Nobody();
        using var recorder = new StatementRecorder();

        using var opened = await nobody.UseLinkAsync(token, "lookup");
        await AssertAsksAsync(recorder, times: 1);

        recorder.Clear();
        using var made = await nobody.UseLinkAsync(token[..^4] + "AAAA", "lookup");

        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(made.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(recorder.Statements).IsEmpty();
    }

    /// <summary>The business is held, then its owners and its invitations are read, and all of it is saved at once.</summary>
    [Test]
    public async Task Inviting_HoldsTheBusiness_AndSavesOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        using var client = app.Proven(juana);
        using var recorder = new StatementRecorder();

        using var invited = await client.InviteAsync(business, KnownPeople.NewAddress());

        await Assert.That(invited.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await AssertAsksAsync(recorder, times: 4);
    }

    /// <summary>Which business it is of is asked before the work begins, and asked again once it is held.</summary>
    [Test]
    public async Task Accepting_FindsTheBusiness_HoldsIt_AndSavesOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        using var client = app.Person(martin);
        using var recorder = new StatementRecorder();

        using var accepted = await client.AnswerAsync(invitation, "acceptance");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 5);
    }

    [Test]
    public async Task Leaving_HoldsTheBusiness_AndSavesOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        using var client = app.Person(await app.JoinAsync(juana, business));
        using var recorder = new StatementRecorder();

        using var left = await client.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/me"));

        await Assert.That(left.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 4);
    }

    /// <summary>The offer is in the row of the business: it costs no statement, and neither does showing it.</summary>
    [Test]
    public async Task Transferring_HoldsTheBusiness_AndSavesOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        using var primary = app.Proven(juana);
        using var chosen = app.Proven(martin);
        using var recorder = new StatementRecorder();

        using var offered = await primary.OfferAsync(business, martin);
        await AssertAsksAsync(recorder, times: 4);

        recorder.Clear();
        await chosen.JsonAsync($"v1/businesses/{business}");
        await AssertAsksAsync(recorder, times: 1);

        recorder.Clear();
        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");

        await Assert.That(offered.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 4);
    }

    [Test]
    public async Task ClosingAndReopening_HoldTheBusiness_AndSaveOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        await app.JoinAsync(juana, business);
        using var client = app.Proven(juana);
        using var recorder = new StatementRecorder();

        using var closed = await client.CloseAsync(business);
        await AssertAsksAsync(recorder, times: 4);

        recorder.Clear();
        using var reopened = await client.ReopenAsync(business);

        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(reopened.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 4);
    }

    [Test]
    public async Task Removing_HoldsTheBusiness_AndSavesOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        using var client = app.Proven(juana);
        using var recorder = new StatementRecorder();

        using var removed = await client.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/{martin.Id}"));

        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 4);
    }

    [Test]
    public async Task SendingAgainAndCancelling_HoldTheBusiness_AndSaveOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        var invitation = await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        var path = $"v1/businesses/{business}/owner-invitations/{invitation}";
        using var client = app.Person(juana);
        using var recorder = new StatementRecorder();

        using var sent = await client.PostAsync(BusinessSteps.At($"{path}/links"), content: null);
        await AssertAsksAsync(recorder, times: 4);

        recorder.Clear();
        using var cancelled = await client.DeleteAsync(BusinessSteps.At(path));

        await Assert.That(sent.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(cancelled.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 4);
    }

    /// <summary>It is of no business until it says which one, and then it is held.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task SayingNo_FindsTheBusiness_HoldsIt_AndSavesOnce(bool hasAccount)
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        var token = OwnerSteps.TokenOf(await app.MailAsync(martin.Email, "Juana te invitó a La Esquina"));
        using var client = hasAccount ? app.Person(martin) : app.Nobody();
        using var recorder = new StatementRecorder();

        using var refused = hasAccount
            ? await client.AnswerAsync(invitation, "refusal")
            : await client.UseLinkAsync(token, "refusal");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertAsksAsync(recorder, times: 5);
    }

    [Test]
    public async Task Clock_FindsWhatIsDue_WithoutReadingTheRest()
    {
        using var recorder = new StatementRecorder();

        await app.SettleAsync();

        var asked = recorder.Statements.Where(statement => statement.Text.Contains("UNION", StringComparison.Ordinal));
        await Assert.That(asked).Count().IsEqualTo(1);
        await AssertIsIndexedAsync(asked);
    }

    private async Task<(IdentityPerson Juana, Guid Business)> NewOwnerAsync()
    {
        var juana = app.People.Register("Juana");
        return (juana, await app.NewBusinessAsync(juana.Id, language: "es"));
    }

    private async Task AssertAsksAsync(StatementRecorder recorder, int times)
    {
        await Assert
            .That(recorder.Statements)
            .Count()
            .IsEqualTo(times)
            .Because(string.Join("\n---\n", recorder.Statements.Select(statement => statement.Text)));
        await AssertIsIndexedAsync(
            recorder.Statements.Where(statement => statement.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    private async Task AssertIsIndexedAsync(IEnumerable<Statement> statements)
    {
        TenantId tenant = new(Guid.CreateVersion7());
        foreach (var statement in statements)
        {
            var reads = await app.ReadsOfAsync(tenant, statement);
            await Assert.That(reads).IsNotEmpty();
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty().Because(statement.Text);
        }
    }
}
