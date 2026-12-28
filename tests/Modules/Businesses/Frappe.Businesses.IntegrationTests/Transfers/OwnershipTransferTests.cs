using System.Net;
using System.Text.Json;
using Frappe.Identity.Contracts;

namespace Frappe.Businesses.IntegrationTests.Transfers;

/// <summary>A business passes to another of its owners, who has to want it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class OwnershipTransferTests(BusinessesApp app)
{
    [Test]
    public async Task Business_PassesToWhoeverAccepts_AndBothAreTold()
    {
        var (juana, martin, business) = await NewPairAsync();
        var waiting = await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        using var primary = app.Proven(juana);
        using var chosen = app.Proven(martin);

        using var offered = await primary.OfferAsync(business, martin);

        await Assert.That(offered.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That((await offered.JsonAsync()).GetProperty("personId").GetGuid()).IsEqualTo(martin.Id);
        var before = await chosen.JsonAsync($"v1/businesses/{business}");
        await Assert
            .That(before.GetProperty("ownershipTransfer").GetProperty("personId").GetGuid())
            .IsEqualTo(martin.Id);
        await Assert.That(PermissionsOf(before)).Contains("businesses.ownership_transfer.answer");
        var asked = await app.MailAsync(martin.Email, "Juana Pérez quiere dejarte a cargo de La Esquina");
        await Assert.That(asked.Text).Contains($"https://console.test/businesses/{business}/ownership-transfer");
        // Whoever offered it is told too: it may have been somebody who knows their password.
        var warned = await app.MailAsync(juana.Email, "Ofreciste dejar La Esquina a cargo de Martín Gómez");
        await Assert.That(warned.Text).Contains($"https://console.test/businesses/{business}/ownership-transfer");

        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var after = await chosen.JsonAsync($"v1/businesses/{business}");
        await Assert.That(after.GetProperty("role").GetString()).IsEqualTo("primaryOwner");
        await Assert.That(after.GetProperty("ownershipTransfer").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That((await primary.JsonAsync($"v1/businesses/{business}")).GetProperty("role").GetString())
            .IsEqualTo("owner");
        foreach (var person in new[] { juana, martin })
        {
            var told = await app.MailAsync(person.Email, "La Esquina ahora está a cargo de Martín Gómez");
            await Assert
                .That(told.Text)
                .Contains("Juana Pérez le traspasó el negocio")
                .And.Contains("support@frappe.la");
        }

        // What Juana had left open is of nobody, and what is written down is what support would undo.
        var kept = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT concat_ws('|', from_person_id, to_person_id,
                (SELECT ended_at IS NOT NULL FROM businesses.owner_invitations WHERE id = '{waiting}'))
            FROM businesses.ownership_transfers WHERE business_id = '{business}'
            """
        );
        await Assert.That(kept).IsEqualTo($"{juana.Id}|{martin.Id}|t");
    }

    [Test]
    public async Task WhoeverSaysNo_LeavesItAsItWas_AndThePrimaryOwnerIsTold()
    {
        var (juana, martin, business) = await NewPairAsync();
        await OfferAsync(juana, martin, business);
        using var chosen = app.Person(martin);

        using var declined = await chosen.AnswerOfferAsync(business, "refusal");
        using var again = await chosen.AnswerOfferAsync(business, "refusal");

        await Assert.That(declined.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var told = await app.MailAsync(juana.Email, "Martín Gómez no aceptó el traspaso");
        await Assert.That(told.Text).Contains($"https://console.test/businesses/{business}/owners");
    }

    [Test]
    public async Task WithdrawnOffer_IsGoodNoMore_AndAnotherMayBeMade()
    {
        var (juana, martin, business) = await NewPairAsync();
        await OfferAsync(juana, martin, business);
        using var primary = app.Proven(juana);
        using var chosen = app.Proven(martin);

        using var second = await primary.OfferAsync(business, martin);
        using var withdrawn = await primary.DeleteAsync(OwnerSteps.TransferAt(business));
        using var late = await chosen.AnswerOfferAsync(business, "acceptance");
        using var another = await primary.OfferAsync(business, martin);

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await second.ProblemAsync()).Contains("businesses.ownership_transfer.already_open");
        await Assert.That(withdrawn.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(another.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    /// <summary>Each offer is a mail that whoever gets it did not ask for.</summary>
    [Test]
    public async Task SixthOfferOfTheDay_ToTheSamePerson_WaitsForTomorrow()
    {
        var (juana, martin, business) = await NewPairAsync();
        using var primary = app.Proven(juana);
        for (var time = 0; time < 5; time++)
        {
            using var offered = await primary.OfferAsync(business, martin);
            offered.EnsureSuccessStatusCode();
            using var withdrawn = await primary.DeleteAsync(OwnerSteps.TransferAt(business));
            withdrawn.EnsureSuccessStatusCode();
        }

        using var sixth = await primary.OfferAsync(business, martin);

        await Assert.That(sixth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(await sixth.ProblemAsync()).Contains("businesses.ownership_transfer.too_soon");
        await Assert.That(sixth.Headers.RetryAfter).IsNotNull();
        var shown = await primary.JsonAsync($"v1/businesses/{business}");
        await Assert.That(shown.GetProperty("ownershipTransfer").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task OfferingAndAccepting_AskForThePassword_AndEachIsOfOnePerson()
    {
        var (juana, martin, business) = await NewPairAsync();
        var ana = await app.JoinAsync(juana, business, "Ana");
        using var unproven = app.Person(juana);
        using var chosen = app.Person(martin);
        using var other = app.Proven(ana);

        using var withoutPassword = await unproven.OfferAsync(business, martin);
        using var byAnother = await other.OfferAsync(business, ana);
        await OfferAsync(juana, martin, business);
        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");
        using var stolen = await other.AnswerOfferAsync(business, "acceptance");

        await Assert.That(await withoutPassword.ProblemAsync()).Contains("platform.request.reauthentication_required");
        await Assert.That(await byAnother.ProblemAsync()).Contains("businesses.owner.not_primary");
        await Assert.That(await accepted.ProblemAsync()).Contains("platform.request.reauthentication_required");
        await Assert.That(stolen.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await stolen.ProblemAsync()).Contains("businesses.ownership_transfer.other_person");
    }

    [Test]
    public async Task OfferToNobody_SaysWhichFieldIsMissing()
    {
        var (juana, _, business) = await NewPairAsync();
        using var client = app.Proven(juana);

        using var refused = await client.OfferAsync(business, new { });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains("personId");
    }

    /// <summary>One that is over is not shown, whether or not the clock has passed.</summary>
    [Test]
    public async Task ExpiredOffer_IsNotShown_NorAccepted()
    {
        var (juana, martin, business) = await NewPairAsync();
        await OfferAsync(juana, martin, business);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE businesses.businesses SET transfer_offer_expires_at = now() WHERE id = '{business}'"
        );
        using var chosen = app.Proven(martin);

        var shown = await chosen.JsonAsync($"v1/businesses/{business}");
        using var late = await chosen.AnswerOfferAsync(business, "acceptance");

        await Assert.That(shown.GetProperty("ownershipTransfer").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(PermissionsOf(shown)).DoesNotContain("businesses.ownership_transfer.answer");
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>Each takes the business first: whoever comes second sees what the first one did.</summary>
    [Test]
    [Repeat(5)]
    public async Task AcceptedAndRemovedAtOnce_ThereIsOnePrimaryOwner_AndTheyAreAnOwner()
    {
        var (juana, martin, business) = await NewPairAsync();
        await OfferAsync(juana, martin, business);
        using var primary = app.Proven(juana);
        using var chosen = app.Proven(martin);

        var answers = await Task.WhenAll(
            chosen.AnswerOfferAsync(business, "acceptance"),
            chosen.AnswerOfferAsync(business, "acceptance"),
            primary.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/{martin.Id}")),
            primary.DeleteAsync(OwnerSteps.TransferAt(business))
        );

        await Assert.That(answers.Count(answer => answer.IsSuccessStatusCode)).IsBetween(1, 2);
        await Assert.That(answers.Take(2).Count(answer => answer.IsSuccessStatusCode)).IsLessThanOrEqualTo(1);
        var isHanded = answers.Take(2).Any(answer => answer.IsSuccessStatusCode);
        var owners = await app.OwnersAsync(isHanded ? martin : juana, business);
        await Assert
            .That(
                owners
                    .Single(owner => owner.GetProperty("role").GetString() is "primaryOwner")
                    .GetProperty("personId")
                    .GetGuid()
            )
            .IsEqualTo(isHanded ? martin.Id : juana.Id);
        foreach (var answer in answers)
            answer.Dispose();
    }

    private static IReadOnlyList<string?> PermissionsOf(JsonElement business) =>
        [.. business.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString())];

    private async Task OfferAsync(IdentityPerson from, IdentityPerson to, Guid business)
    {
        using var client = app.Proven(from);
        using var offered = await client.OfferAsync(business, to);
        offered.EnsureSuccessStatusCode();
    }

    private async Task<(IdentityPerson Juana, IdentityPerson Martin, Guid Business)> NewPairAsync()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        return (juana, await app.JoinAsync(juana, business), business);
    }
}
