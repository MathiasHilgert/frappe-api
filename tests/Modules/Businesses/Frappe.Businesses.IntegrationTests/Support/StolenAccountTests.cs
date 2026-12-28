using System.Net;
using Frappe.Identity.Contracts;
using Frappe.Identity.Contracts.Events;
using Frappe.Platform.Messaging;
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

        await GiveBackAsync(juana, TimeProvider.System.GetUtcNow());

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

    /// <summary>Whoever helps the thief accepts once the account is hers, before anybody cuts it short.</summary>
    [Test]
    public async Task BusinessAcceptedAfterTheAccountWasGivenBack_IsHersAgain()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var takenAt = TimeProvider.System.GetUtcNow();
        using var primary = app.Proven(juana);
        using var offered = await primary.OfferAsync(business, martin);
        offered.EnsureSuccessStatusCode();
        app.People.Steal(juana, takenAt, TimeProvider.System.GetUtcNow());
        using var chosen = app.Proven(martin);
        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");
        accepted.EnsureSuccessStatusCode();

        var lines = await app.SupportAsync(business, "undo-takeover", "--person", $"{juana.Id}");

        await Assert.That(lines.Single()).Contains($"\"previousOwner\":\"{martin.Id}\"");
        var shown = await app.ShowAsync(business);
        await Assert.That(shown.GetProperty("transfers")[0].TryGetProperty("undoneAt", out _)).IsTrue();
        await Assert
            .That(shown.GetProperty("owners").EnumerateArray().Count(one => one.TryGetProperty("invitedAt", out _)))
            .IsEqualTo(1);
    }

    /// <summary>
    /// Whoever the thief handed it to gave it back by themselves, and later on she passed it on: nobody takes it from them.
    /// </summary>
    [Test]
    public async Task BusinessThatCameBackAndSheHandedOverLater_StaysWithWhoeverHasIt()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var zoe = await app.JoinAsync(juana, business, "Zoe");
        var takenAt = TimeProvider.System.GetUtcNow();
        await HandOverAsync(business, juana, martin);
        app.People.Steal(juana, takenAt, TimeProvider.System.GetUtcNow());
        await HandOverAsync(business, martin, juana);
        await HandOverAsync(business, juana, zoe);

        var (exit, _) = await app.RunAsync("undo-takeover", "--tenant", $"{business}", "--person", $"{juana.Id}");

        await Assert.That(exit).IsEqualTo(1);
        var owners = await app.OwnersAsync(zoe, business);
        await Assert
            .That(
                owners.Select(owner =>
                    (owner.GetProperty("personId").GetGuid(), owner.GetProperty("role").GetString()!)
                )
            )
            .IsEquivalentTo([(zoe.Id, "primaryOwner"), (juana.Id, "owner"), (martin.Id, "owner")]);
    }

    /// <summary>
    /// The account is hers again and the business is not yet: whoever has it meanwhile has it from the thief, and so does
    /// whoever they let in, also when they give it back by themselves.
    /// </summary>
    [Test]
    public async Task WhoeverCameInBetweenTheAccountAndTheBusinessCameBack_IsOut()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var takenAt = TimeProvider.System.GetUtcNow();
        await HandOverAsync(business, juana, martin);
        app.People.Steal(juana, takenAt, TimeProvider.System.GetUtcNow());
        var accomplice = await app.JoinAsync(martin, business, "Cómplice");
        await HandOverAsync(business, martin, juana);
        var ana = await app.JoinAsync(juana, business, "Ana");

        var lines = await app.SupportAsync(business, "undo-takeover", "--person", $"{juana.Id}");

        await Assert.That(lines.Single()).Contains($"{accomplice.Id}").And.DoesNotContain("previousOwner");
        await Assert
            .That(await OwnersAsync(juana, business))
            .IsEquivalentTo([(juana.Id, "primaryOwner"), (martin.Id, "owner"), (ana.Id, "owner")]);
    }

    /// <summary>
    /// She had the business back, and passed it on before support did anything. Whoever has it keeps it, and hears who is out;
    /// she is not told that it is hers.
    /// </summary>
    [Test]
    public async Task WhoeverTheThiefBroughtIn_IsOut_AlsoWhenSheHandedTheBusinessOverSince()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var zoe = await app.JoinAsync(juana, business, "Zoe");
        var takenAt = TimeProvider.System.GetUtcNow();
        await HandOverAsync(business, juana, martin);
        var bruno = await app.JoinAsync(martin, business, "Bruno");
        app.People.Steal(juana, takenAt, TimeProvider.System.GetUtcNow());
        await HandOverAsync(business, martin, juana);
        await HandOverAsync(business, juana, zoe);

        var lines = await app.SupportAsync(business, "undo-takeover", "--person", $"{juana.Id}");

        await Assert.That(lines.Single()).Contains($"{bruno.Id}").And.DoesNotContain("previousOwner");
        await Assert
            .That(await OwnersAsync(zoe, business))
            .IsEquivalentTo([(zoe.Id, "primaryOwner"), (juana.Id, "owner"), (martin.Id, "owner")]);
        var kept = await app.MailAsync(zoe.Email, "Revisamos quiénes son los dueños de La Esquina");
        await Assert.That(kept.Text).Contains("El negocio sigue a tu cargo.");
        var hers = await app.MailAsync(juana.Email, "Revisamos quiénes son los dueños de La Esquina");
        await Assert
            .That(hers.Text)
            .Contains("Alguien más usó tu cuenta")
            .And.Contains("a cargo de quien lo tiene ahora");
        var gone = await app.MailAsync(bruno.Email, "Ya no formas parte de La Esquina");
        await Assert.That(gone.Text).Contains("quien está a cargo puede invitarte otra vez");
    }

    /// <summary>Support tries every business of the account that was stolen, also those where it commands nothing.</summary>
    [Test]
    public async Task BusinessOfAnotherWhoNeverPassedItOn_IsLeftAsItIs()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var takenAt = TimeProvider.System.GetUtcNow();
        var ana = await app.JoinAsync(juana, business, "Ana");
        app.People.Steal(martin, takenAt, TimeProvider.System.GetUtcNow());

        var (exit, _) = await app.RunAsync("undo-takeover", "--tenant", $"{business}", "--person", $"{martin.Id}");

        await Assert.That(exit).IsEqualTo(1);
        await Assert
            .That(await OwnersAsync(juana, business))
            .IsEquivalentTo([(juana.Id, "primaryOwner"), (martin.Id, "owner"), (ana.Id, "owner")]);
    }

    /// <summary>Somebody had her account while the business was of another person, who had it from her: nothing of it was hers.</summary>
    [Test]
    public async Task WhoeverAnotherPrimaryOwnerLetInMeanwhile_Stays()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        await HandOverAsync(business, juana, martin);
        var takenAt = TimeProvider.System.GetUtcNow();
        var ana = await app.JoinAsync(martin, business, "Ana");
        app.People.Steal(juana, takenAt, TimeProvider.System.GetUtcNow());
        await HandOverAsync(business, martin, juana);

        var (exit, _) = await app.RunAsync("undo-takeover", "--tenant", $"{business}", "--person", $"{juana.Id}");

        await Assert.That(exit).IsEqualTo(1);
        await Assert
            .That(await OwnersAsync(juana, business))
            .IsEquivalentTo([(juana.Id, "primaryOwner"), (martin.Id, "owner"), (ana.Id, "owner")]);
    }

    /// <summary>The event is heard late: what she sent since her account is hers is good.</summary>
    [Test]
    public async Task AccountGivenBack_WhatSheSentSince_IsStillGood()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var givenBackAt = TimeProvider.System.GetUtcNow();
        var ana = app.People.Register("Ana");
        var invitation = await app.InvitedAsync(juana, business, ana.Email);

        await GiveBackAsync(juana, givenBackAt);

        using var guest = app.Person(ana);
        using var accepted = await guest.AnswerAsync(invitation, "acceptance");
        await Assert.That(accepted.IsSuccessStatusCode).IsTrue();
    }

    /// <summary>Identity says it, and the module has heard it when this ends.</summary>
    private async Task GiveBackAsync(IdentityPerson person, DateTimeOffset at)
    {
        MessageEnvelope envelope = new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.identity",
            Type = "frappe.identity.account.given_back.v1",
            Time = at,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };
        await app.Broker.PublishAsync(new AccountGivenBackV1(person.Id, at.AddDays(-1), at), envelope);
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM businesses.inbox_messages WHERE message_id = '{envelope.Id}'"
                ) == 1,
            "the module hears that the account was given back"
        );
    }

    private async Task<IEnumerable<(Guid Id, string Role)>> OwnersAsync(IdentityPerson asked, Guid business) =>
        (await app.OwnersAsync(asked, business)).Select(owner =>
            (owner.GetProperty("personId").GetGuid(), owner.GetProperty("role").GetString()!)
        );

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
