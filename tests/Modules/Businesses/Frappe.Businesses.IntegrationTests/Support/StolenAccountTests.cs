using System.Net;
using Frappe.Businesses.Application.Support.CutShortWhatWaits;
using Frappe.Identity.Contracts;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Support;

/// <summary>Somebody took the account of Juana, and support gave it back.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class StolenAccountTests(BusinessesApp app)
{
    [Test]
    public async Task BusinessTheThiefTook_IsHersAgain_AndEverybodyIsTold()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var takenAt = TimeProvider.System.GetUtcNow();
        var thief = await app.JoinAsync(juana, business, "Ladrón");
        await HandOverAsync(business, juana, thief);
        using var stolen = app.Proven(thief);
        using var removed = await stolen.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/{juana.Id}"));
        removed.EnsureSuccessStatusCode();
        app.People.Steal(juana, takenAt, TimeProvider.System.GetUtcNow());

        var lines = await app.SupportAsync(business, "undo-takeover", "--person", $"{juana.Id}");

        await Assert.That(lines.Single()).Contains($"\"previousOwner\":\"{thief.Id}\"").And.Contains("takenOut");
        var owners = await app.OwnersAsync(juana, business);
        await Assert
            .That(
                owners.Select(owner =>
                    (owner.GetProperty("personId").GetGuid(), owner.GetProperty("role").GetString()!)
                )
            )
            .IsEquivalentTo([(juana.Id, "primaryOwner"), (martin.Id, "owner")]);
        using var looked = await stolen.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        await Assert.That(looked.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var back = await app.MailAsync(juana.Email, "La Esquina está a tu cargo");
        await Assert.That(back.Text).Contains("Alguien más usó tu cuenta");
        await app.MailAsync(thief.Email, "Ya no formas parte de La Esquina");
        var (again, _) = await app.RunAsync("undo-takeover", "--tenant", $"{business}", "--person", $"{juana.Id}");
        await Assert.That(again).IsEqualTo(1);
    }

    /// <summary>It happened before anybody took her account, so it was her: support cannot undo it with this.</summary>
    [Test]
    public async Task BusinessSheHandedOver_StaysWithWhoeverHasIt()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        await HandOverAsync(business, juana, martin);
        var now = TimeProvider.System.GetUtcNow();
        app.People.Steal(juana, now, now);

        var (exit, _) = await app.RunAsync("undo-takeover", "--tenant", $"{business}", "--person", $"{juana.Id}");

        await Assert.That(exit).IsEqualTo(1);
        var shown = await app.ShowAsync(business);
        await Assert.That(shown.GetProperty("transfers")[0].TryGetProperty("undoneAt", out _)).IsFalse();
        await Assert.That(await app.OwnersAsync(martin, business)).Count().IsEqualTo(2);
    }

    /// <summary>The links that were sent in her name are good for nothing as soon as her account is hers.</summary>
    [Test]
    public async Task AccountGivenBack_NobodyComesInByWhatWasSentInItsName()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var ana = app.People.Register("Ana");
        var invitation = await app.InvitedAsync(juana, business, ana.Email);
        using var primary = app.Proven(juana);
        using var offered = await primary.OfferAsync(business, martin);
        offered.EnsureSuccessStatusCode();

        var done = await app.SystemInNoTenant().SendAsync<CutShortWhatWaits, Result>(new(new(juana.Id)));

        await Assert.That(done.Value!.IsSuccess).IsTrue();
        using var guest = app.Person(ana);
        using var late = await guest.AnswerAsync(invitation, "acceptance");
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        using var chosen = app.Proven(martin);
        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");
        await Assert.That(accepted.IsSuccessStatusCode).IsFalse();
        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(2);
        await app.SettleAsync();
        await FrappeApp.WaitUntilAsync(
            async () => (await app.ShowAsync(business)).TryGetProperty("offeredTo", out _) is false,
            "the business ends what was cut short"
        );
    }

    private async Task HandOverAsync(Guid business, IdentityPerson from, IdentityPerson to)
    {
        using var primary = app.Proven(from);
        using var offered = await primary.OfferAsync(business, to);
        offered.EnsureSuccessStatusCode();
        using var chosen = app.Proven(to);
        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");
        accepted.EnsureSuccessStatusCode();
    }
}
