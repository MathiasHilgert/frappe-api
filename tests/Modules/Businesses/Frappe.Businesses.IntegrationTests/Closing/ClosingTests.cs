using System.Net;
using System.Text.Json;
using Frappe.Identity.Contracts;

namespace Frappe.Businesses.IntegrationTests.Closing;

/// <summary>A business is closed, and whoever closed it may think better of it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class ClosingTests(BusinessesApp app)
{
    [Test]
    public async Task ClosedBusiness_IsOnlyLookedAt_UntilItIsOpenedAgain_AndEveryOwnerIsTold()
    {
        var (juana, martin, business) = await NewPairAsync();
        using var primary = app.Proven(juana);
        using var owner = app.Proven(martin);
        var invited = KnownPeople.NewAddress();
        await app.InvitedAsync(juana, business, invited);

        using var closed = await primary.CloseAsync(business);

        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var closesOn = (await closed.JsonAsync()).GetProperty("closesOn").GetDateTimeOffset();
        await Assert.That(closesOn - TimeProvider.System.GetUtcNow()).IsGreaterThan(TimeSpan.FromDays(29.9));
        var shown = await primary.JsonAsync($"v1/businesses/{business}");
        await Assert.That(shown.GetProperty("state").GetString()).IsEqualTo("closing");
        await Assert
            .That(PermissionsOf(shown))
            .Contains("businesses.business.reopen")
            .And.DoesNotContain("businesses.business.close");
        using var edited = await owner.EditAsync(business, new { name = "La Otra" });
        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await app.OwnersAsync(martin, business)).Count().IsEqualTo(2);
        await app.MailAsync(juana.Email, "La Esquina se cerró");
        var told = await app.MailAsync(martin.Email, "La Esquina se cerró");
        await Assert.That(told.Text).Contains("Juana Pérez lo cerró").And.Contains("support@frappe.la");

        using var reopened = await primary.ReopenAsync(business);

        await Assert.That(reopened.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var after = await primary.JsonAsync($"v1/businesses/{business}");
        await Assert.That(after.GetProperty("state").GetString()).IsEqualTo("open");
        await Assert.That(PermissionsOf(after)).Contains("businesses.business.close");
        await app.MailAsync(juana.Email, "La Esquina volvió a abrir");
        await app.MailAsync(martin.Email, "La Esquina volvió a abrir");
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"""
                    SELECT count(*) FROM businesses.owner_invitations
                    WHERE business_id = '{business}' AND ended_at IS NULL
                    """
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task Closing_AsksForThePassword_AndBothAreOfThePrimaryOwner()
    {
        var (juana, martin, business) = await NewPairAsync();
        using var unproven = app.Person(juana);
        using var other = app.Proven(martin);

        using var withoutPassword = await unproven.CloseAsync(business);
        using var byAnother = await other.CloseAsync(business);
        using var early = await unproven.ReopenAsync(business);
        await app.BringToAsync(business, "closing");
        using var openedByAnother = await other.ReopenAsync(business);
        using var opened = await unproven.ReopenAsync(business);

        await Assert.That(await withoutPassword.ProblemAsync()).Contains("platform.request.reauthentication_required");
        await Assert.That(await byAnother.ProblemAsync()).Contains("businesses.owner.not_primary");
        await Assert.That(byAnother.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await early.ProblemAsync()).Contains("businesses.business.not_closed");
        await Assert.That(await openedByAnother.ProblemAsync()).Contains("businesses.owner.not_primary");
        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>Whoever is suspended may still close, and support has to lift that before it is opened again.</summary>
    [Test]
    public async Task SuspendedBusiness_IsClosed_AndNotOpenedAgain()
    {
        var (juana, _, business) = await NewPairAsync();
        await app.BringToAsync(business, "suspended");
        using var primary = app.Proven(juana);

        using var closed = await primary.CloseAsync(business);
        using var twice = await primary.CloseAsync(business);
        using var reopened = await primary.ReopenAsync(business);

        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(twice.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await twice.ProblemAsync()).Contains("businesses.business.already_closed");
        await Assert.That(reopened.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await reopened.ProblemAsync()).Contains("businesses.business.is_suspended");
        var told = await app.MailAsync(juana.Email, "La Esquina se cerró");
        await Assert.That(told.Text).Contains("También está suspendido");
    }

    /// <summary>Each closure is a mail to every owner.</summary>
    [Test]
    public async Task SixthClosureOfTheDay_WaitsForTomorrow()
    {
        var (juana, _, business) = await NewPairAsync();
        using var primary = app.Proven(juana);
        for (var time = 0; time < 5; time++)
        {
            using var closed = await primary.CloseAsync(business);
            closed.EnsureSuccessStatusCode();
            using var reopened = await primary.ReopenAsync(business);
            reopened.EnsureSuccessStatusCode();
        }

        using var sixth = await primary.CloseAsync(business);

        await Assert.That(sixth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(await sixth.ProblemAsync()).Contains("businesses.business.too_soon");
        var shown = await primary.JsonAsync($"v1/businesses/{business}");
        await Assert.That(shown.GetProperty("state").GetString()).IsEqualTo("open");
    }

    [Test]
    public async Task ArchivedBusiness_IsThereForNobody()
    {
        var (juana, _, business) = await NewPairAsync();
        await app.BringToAsync(business, "archived");
        using var primary = app.Proven(juana);

        using var reopened = await primary.ReopenAsync(business);

        await Assert.That(reopened.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>Each takes the business first: nobody comes in after it was closed.</summary>
    [Test]
    [Repeat(5)]
    public async Task ClosedAndAcceptedAtOnce_NobodyIsLeftHalfWay()
    {
        var (juana, martin, business) = await NewPairAsync();
        var ana = app.People.Register("Ana");
        var invitation = await app.InvitedAsync(juana, business, ana.Email);
        using var primary = app.Proven(juana);
        using var chosen = app.Proven(martin);
        using var guest = app.Person(ana);
        using var offered = await primary.OfferAsync(business, martin);
        offered.EnsureSuccessStatusCode();

        var answers = await Task.WhenAll(
            primary.CloseAsync(business),
            primary.CloseAsync(business),
            chosen.AnswerOfferAsync(business, "acceptance"),
            guest.AnswerAsync(invitation, "acceptance")
        );

        // Either the business passed to Martín, and Juana could not close it any more, or she closed it once.
        await Assert.That(answers.Take(3).Count(answer => answer.IsSuccessStatusCode)).IsEqualTo(1);
        var isHanded = answers[2].IsSuccessStatusCode;
        var state = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT concat_ws('|', closed_at IS NOT NULL, transfer_offered_to IS NULL, primary_owner_id,
                (SELECT count(*) FROM businesses.owner_invitations WHERE business_id = '{business}' AND ended_at IS NULL),
                (SELECT count(*) FROM businesses.owners WHERE business_id = '{business}' AND person_id = '{ana.Id}'))
            FROM businesses.businesses WHERE id = '{business}'
            """
        );
        var isIn = answers[3].IsSuccessStatusCode ? 1 : 0;
        await Assert.That(state).IsEqualTo($"{(isHanded ? 'f' : 't')}|t|{(isHanded ? martin.Id : juana.Id)}|0|{isIn}");
        var late = await app.ScalarAsOwnerAsync<long>(
            $"""
            SELECT count(*) FROM businesses.owners AS owner
            JOIN businesses.businesses AS business ON business.id = owner.business_id
            WHERE business.id = '{business}' AND owner.since > business.closed_at
            """
        );
        await Assert.That(late).IsEqualTo(0);
        foreach (var answer in answers)
            answer.Dispose();
    }

    private static IReadOnlyList<string?> PermissionsOf(JsonElement business) =>
        [.. business.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString())];

    private async Task<(IdentityPerson Juana, IdentityPerson Martin, Guid Business)> NewPairAsync()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        return (juana, await app.JoinAsync(juana, business), business);
    }
}
