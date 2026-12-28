using System.Net;
using Frappe.Identity.Contracts;

namespace Frappe.Businesses.IntegrationTests.Invitations;

/// <summary>Whoever changes who commands takes turns: two at once leave the business as one after the other would.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class InvitationRaceTests(BusinessesApp app)
{
    [Test]
    [Repeat(5)]
    public async Task AcceptedAndCancelledAtOnce_OnlyOneIsDone()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        using var primary = app.Person(juana);
        using var invited = app.Person(martin);

        var answers = await Task.WhenAll(
            invited.AnswerAsync(invitation, "acceptance"),
            primary.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owner-invitations/{invitation}"))
        );

        await Assert.That(answers.Count(answer => answer.IsSuccessStatusCode)).IsEqualTo(1);
        await Assert
            .That(await app.OwnersAsync(juana, business))
            .Count()
            .IsEqualTo(answers[0].IsSuccessStatusCode ? 2 : 1);
        Dispose(answers);
    }

    [Test]
    public async Task OneInvitationAnsweredManyTimesAtOnce_MakesOneOwner()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        using var client = app.Person(martin);

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => client.AnswerAsync(invitation, "acceptance"))
        );

        await Assert.That(answers.Count(answer => answer.IsSuccessStatusCode)).IsEqualTo(1);
        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(2);
        Dispose(answers);
    }

    [Test]
    public async Task SameAddressInvitedManyTimesAtOnce_HasOneInvitation()
    {
        var (juana, business) = await NewOwnerAsync();
        var address = KnownPeople.NewAddress();
        using var client = app.Proven(juana);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.InviteAsync(business, address)));

        await Assert.That(answers.Count(answer => answer.StatusCode is HttpStatusCode.Created)).IsEqualTo(1);
        await Assert.That(answers.Count(answer => answer.StatusCode is HttpStatusCode.Conflict)).IsEqualTo(5);
        Dispose(answers);
    }

    [Test]
    public async Task EleventhPlace_IsGivenToNobody_HoweverManyAskAtOnce()
    {
        var (juana, business) = await NewOwnerAsync();
        using var client = app.Proven(juana);

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 12).Select(_ => client.InviteAsync(business, KnownPeople.NewAddress()))
        );

        // They and nine more.
        await Assert.That(answers.Count(answer => answer.StatusCode is HttpStatusCode.Created)).IsEqualTo(9);
        var refused = answers.First(answer => !answer.IsSuccessStatusCode);
        await Assert.That(await refused.ProblemAsync()).Contains("businesses.owner.limit_reached");
        Dispose(answers);
    }

    private static void Dispose(IEnumerable<HttpResponseMessage> answers)
    {
        foreach (var answer in answers)
            answer.Dispose();
    }

    private async Task<(IdentityPerson Juana, Guid Business)> NewOwnerAsync()
    {
        var juana = app.People.Register("Juana");
        return (juana, await app.NewBusinessAsync(juana.Id));
    }
}
