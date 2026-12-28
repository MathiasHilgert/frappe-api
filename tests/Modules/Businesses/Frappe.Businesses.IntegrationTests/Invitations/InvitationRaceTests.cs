using System.Net;
using Frappe.Identity.Contracts;
using Npgsql;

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
    [Repeat(5)]
    public async Task RemovedAndLeavingAtOnce_OnlyOneIsDone()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        using var primary = app.Proven(juana);
        using var leaving = app.Person(martin);

        var answers = await Task.WhenAll(
            primary.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/{martin.Id}")),
            leaving.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/me"))
        );

        await Assert.That(answers.Count(answer => answer.IsSuccessStatusCode)).IsEqualTo(1);
        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(1);
        Dispose(answers);
    }

    /// <summary>Whatever the code does, PostgreSQL keeps one for each address of a business.</summary>
    [Test]
    public async Task SecondOpenInvitationOfAnAddress_IsNotSaved()
    {
        var (juana, business) = await NewOwnerAsync();
        var invitation = await app.InvitedAsync(juana, business, KnownPeople.NewAddress());

        var refused = await Assert
            .That(() =>
                app.ExecuteAsOwnerAsync(
                    $"""
                    INSERT INTO businesses.owner_invitations
                        (id, business_id, email_lookup, email, expires_at, invited_by, number)
                    SELECT gen_random_uuid(), business_id, email_lookup, email, expires_at, invited_by, number
                    FROM businesses.owner_invitations
                    WHERE id = '{invitation}'
                    """
                )
            )
            .Throws<PostgresException>();

        await Assert.That(refused!.ConstraintName).IsEqualTo("ix_owner_invitations_one_open_per_address");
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
