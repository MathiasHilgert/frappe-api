using System.Net;
using System.Text.Json;
using Frappe.Identity.Contracts;

namespace Frappe.Businesses.IntegrationTests.Invitations;

/// <summary>An invitation from the moment it is sent until somebody answers it, as each of them sees it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class InvitationTests(BusinessesApp app)
{
    [Test]
    public async Task WhoeverIsInvited_OpensTheLink_Accepts_AndIsAnOwner()
    {
        var juana = app.People.Register("Juana", "Pérez", language: "es-AR");
        var business = await app.NewBusinessAsync(juana.Id, "La Esquina", "es-AR");
        var address = KnownPeople.NewAddress();

        var invitation = await app.InvitedAsync(juana, business, address);

        var mail = await app.MailAsync(address, "Juana Pérez te invitó a La Esquina");
        await Assert.That(mail.Text).Contains("Si aceptás, vas a ser parte de los dueños");
        await Assert.That(mail.Text).Contains("¿No conocés a Juana? Podés ignorar este mail.");

        // Before there is an account, the link says all it takes to make one.
        using var nobody = app.Nobody();
        using var opened = await nobody.UseLinkAsync(OwnerSteps.TokenOf(mail), "lookup");
        var details = await opened.JsonAsync();
        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(details.GetProperty("id").GetGuid()).IsEqualTo(invitation);
        await Assert.That(details.GetProperty("business").GetProperty("name").GetString()).IsEqualTo("La Esquina");
        await Assert.That(details.GetProperty("invitedBy").GetString()).IsEqualTo("Juana Pérez");
        await Assert.That(details.GetProperty("email").GetString()).IsEqualTo(address);
        await Assert.That(details.GetProperty("needsAccount").GetBoolean()).IsTrue();

        var martin = app.People.Register("Martín", "Gómez", address);
        using var client = app.Person(martin);
        var mine = await client.JsonAsync("v1/me/owner-invitations");
        await Assert.That(mine.GetProperty("items")[0].GetProperty("id").GetGuid()).IsEqualTo(invitation);

        using var accepted = await client.AnswerAsync(invitation, "acceptance");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var owners = await app.OwnersAsync(martin, business);
        await Assert
            .That(owners.Select(owner => $"{owner.GetProperty("givenName")} {owner.GetProperty("role")}"))
            .IsEquivalentTo(["Juana primaryOwner", "Martín owner"]);
        var told = await app.MailAsync(juana.Email, "Martín Gómez ya es parte de La Esquina");
        await Assert.That(told.Text).Contains($"https://console.test/businesses/{business}/owners");

        // It was good once.
        using var again = await nobody.UseLinkAsync(OwnerSteps.TokenOf(mail), "lookup");
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That((await client.JsonAsync("v1/me/owner-invitations")).GetProperty("items").GetArrayLength())
            .IsEqualTo(0);
    }

    [Test]
    public async Task WhoeverHasTheLinkAndNoAccount_SaysNo_AndThePrimaryOwnerIsTold()
    {
        var (juana, business) = await NewOwnerAsync();
        var address = KnownPeople.NewAddress();
        await app.InvitedAsync(juana, business, address);
        var token = OwnerSteps.TokenOf(await app.MailAsync(address, "Juana Pérez te invitó a La Esquina"));
        using var nobody = app.Nobody();

        using var refused = await nobody.UseLinkAsync(token, "refusal");

        // The link is good no more at once, and the business hears of it when it settles.
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        using var opened = await nobody.UseLinkAsync(token, "lookup");
        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await OpenAsync(juana, business)).IsEmpty();

        await app.SettleAsync();

        var told = await app.MailAsync(juana.Email, $"{address} no aceptó tu invitación");
        await Assert.That(told.Text).Contains("No formará parte de La Esquina.");
    }

    [Test]
    public async Task SomebodyWithAnAccount_SaysNo_AndMayBeInvitedAgain()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        using var client = app.Person(martin);

        using var refused = await client.AnswerAsync(invitation, "refusal");
        using var late = await client.AnswerAsync(invitation, "acceptance");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await app.SettleAsync();
        await app.MailAsync(juana.Email, $"{martin.Email} no aceptó tu invitación");

        // Whoever is in the business reads what happened there, and not which account said no.
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{business}' AND actor_id = '{martin.Id}'"
                )
            )
            .IsEqualTo(0);
        await app.InvitedAsync(juana, business, martin.Email);
    }

    [Test]
    public async Task DomainWithAccents_IsOneAddress_WhicheverWayItIsWritten()
    {
        var (juana, business) = await NewOwnerAsync();
        var name = $"{Guid.CreateVersion7():N}";
        var invitation = await app.InvitedAsync(juana, business, $"{name}@xn--pea-8ma.example");
        using var owner = app.Proven(juana);
        using var martin = app.Person(app.People.Register("Martín", email: $"{name}@peña.example"));

        using var second = await owner.InviteAsync(business, $"{name}@peña.example");
        using var accepted = await martin.AnswerAsync(invitation, "acceptance");
        using var third = await owner.InviteAsync(business, $"{name}@xn--pea-8ma.example");

        await Assert.That(await second.ProblemAsync()).Contains("businesses.owner_invitation.already_open");
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await third.ProblemAsync()).Contains("businesses.owner.already_owner");
    }

    [Test]
    public async Task InvitationSentAgain_HasAnotherLink_AndTheOneBeforeIsGoodNoMore()
    {
        var (juana, business) = await NewOwnerAsync();
        var address = KnownPeople.NewAddress();
        var invitation = await app.InvitedAsync(juana, business, address);
        const string subject = "Juana Pérez te invitó a La Esquina";
        var before = OwnerSteps.TokenOf(await app.MailAsync(address, subject));
        using var client = app.Person(juana);

        using var sent = await client.PostAsync(
            BusinessSteps.At($"v1/businesses/{business}/owner-invitations/{invitation}/links"),
            content: null
        );

        await Assert.That(sent.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        var after = OwnerSteps.TokenOf(await app.MailAsync(address, subject, copies: 2));
        using var nobody = app.Nobody();
        using var old = await nobody.UseLinkAsync(before, "lookup");
        using var good = await nobody.UseLinkAsync(after, "lookup");
        await Assert.That(old.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(good.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task CancelledInvitation_IsGoodForNothing()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        var token = OwnerSteps.TokenOf(await app.MailAsync(martin.Email, "Juana Pérez te invitó a La Esquina"));
        using var client = app.Person(juana);

        using var cancelled = await client.DeleteAsync(
            BusinessSteps.At($"v1/businesses/{business}/owner-invitations/{invitation}")
        );

        await Assert.That(cancelled.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertIsOverAsync(invitation, token, app.Person(martin));
    }

    [Test]
    [Arguments("closing")]
    [Arguments("suspended")]
    [Arguments("archived")]
    public async Task InvitationToABusinessThatIsNotOpen_IsGoodForNothing(string state)
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        var token = OwnerSteps.TokenOf(await app.MailAsync(martin.Email, "Juana Pérez te invitó a La Esquina"));

        await app.BringToAsync(business, state);

        await AssertIsOverAsync(invitation, token, app.Person(martin));
    }

    [Test]
    public async Task ExpiredInvitation_IsGoodForNothing_BeforeAnybodyEndsIt_AndHoldsNoPlace()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = app.People.Register("Martín");
        var invitation = await app.InvitedAsync(juana, business, martin.Email);
        var token = OwnerSteps.TokenOf(await app.MailAsync(martin.Email, "Juana Pérez te invitó a La Esquina"));

        await ExpireAsync(invitation);

        await AssertIsOverAsync(invitation, token, app.Person(martin));
        await Assert.That(await OpenAsync(juana, business)).IsEmpty();
        await Assert.That(await app.InvitedAsync(juana, business, martin.Email)).IsNotEqualTo(invitation);
    }

    [Test]
    [Arguments("not-a-token")]
    [Arguments("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task TokenNobodyMade_IsFoundOutWithNoDatabase(string token)
    {
        using var nobody = app.Nobody();
        using var opened = await nobody.UseLinkAsync(token, "lookup");
        using var refused = await nobody.UseLinkAsync(token, "refusal");

        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task SomebodyWithAnotherAddress_CannotAnswerIt()
    {
        var (juana, business) = await NewOwnerAsync();
        var invitation = await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        using var other = app.Person(app.People.Register("Otra"));

        using var accepted = await other.AnswerAsync(invitation, "acceptance");
        using var refused = await other.AnswerAsync(invitation, "refusal");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await accepted.ProblemAsync()).Contains("businesses.owner_invitation.other_address");
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task OnlyThePrimaryOwner_InvitesAndSeesWhoIsInvited()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        using var client = app.Proven(martin);

        using var invited = await client.InviteAsync(business, KnownPeople.NewAddress());
        using var listed = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}/owner-invitations"));

        await Assert.That(invited.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await invited.ProblemAsync()).Contains("businesses.owner.not_primary");
        await Assert.That(listed.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        var shown = await client.JsonAsync($"v1/businesses/{business}");
        var permissions = shown.GetProperty("permissions").EnumerateArray().Select(one => one.GetString()).ToList();
        await Assert.That(permissions).Contains("businesses.owner.leave");
        await Assert.That(permissions).DoesNotContain("businesses.owner.invite");
    }

    [Test]
    public async Task Inviting_AsksForThePassword_AndSaysWhatIsWrong()
    {
        var (juana, business) = await NewOwnerAsync();
        using var client = app.Person(juana);
        using var unproven = await client.InviteAsync(business, KnownPeople.NewAddress());
        using var proven = app.Proven(juana);
        using var noAddress = await proven.InviteAsync(business, "nobody");
        using var herself = await proven.InviteAsync(business, juana.Email.ToUpperInvariant());
        var address = KnownPeople.NewAddress();
        using var first = await proven.InviteAsync(business, address);
        using var second = await proven.InviteAsync(business, address.ToUpperInvariant());

        await Assert.That(unproven.IsSuccessStatusCode).IsFalse();
        await Assert.That(await noAddress.ProblemAsync()).Contains("businesses.invited_email.invalid");
        await Assert.That(await herself.ProblemAsync()).Contains("businesses.owner.already_owner");
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await second.ProblemAsync()).Contains("businesses.owner_invitation.already_open");
    }

    [Test]
    public async Task WhoeverInvites_IsNotToldWhetherTheAddressHasAnAccount()
    {
        var (juana, business) = await NewOwnerAsync();
        using var client = app.Proven(juana);

        using var known = await client.InviteAsync(business, app.People.Register("Martín").Email);
        using var unknown = await client.InviteAsync(business, KnownPeople.NewAddress());

        await Assert.That(FieldsOf(await known.JsonAsync())).IsEqualTo("id,expiresAt");
        await Assert.That(FieldsOf(await unknown.JsonAsync())).IsEqualTo("id,expiresAt");
    }

    [Test]
    public async Task MyInvitations_ComeByPages_TheNewestFirst()
    {
        var martin = app.People.Register("Martín");
        List<Guid> sent = [];
        for (var made = 0; made < 3; made++)
        {
            var (juana, business) = await NewOwnerAsync();
            sent.Add(await app.InvitedAsync(juana, business, martin.Email));
        }

        using var client = app.Person(martin);
        var first = await client.JsonAsync("v1/me/owner-invitations?limit=2");
        var cursor = first.GetProperty("nextCursor").GetString();
        var second = await client.JsonAsync($"v1/me/owner-invitations?limit=2&cursor={cursor}");

        await Assert.That(IdsOf(first)).IsEquivalentTo([sent[2], sent[1]]);
        await Assert.That(IdsOf(second)).IsEquivalentTo([sent[0]]);
    }

    [Test]
    public async Task NameThatLooksLikeALink_IsOnlyTextInTheMail()
    {
        var juana = app.People.Register("Juana", "gana.com/ya");
        var business = await app.NewBusinessAsync(juana.Id, "premio.com", "es");
        var address = KnownPeople.NewAddress();

        await app.InvitedAsync(juana, business, address);

        var mail = await app.MailAsync(address, "Juana gana.\u200Bcom/\u200Bya te invitó a premio.\u200Bcom");
        await Assert.That(mail.Text).DoesNotContain("gana.com").And.DoesNotContain("premio.com");
        await Assert.That(mail.Html).DoesNotContain("gana.com").And.DoesNotContain("premio.com");
    }

    private static string FieldsOf(JsonElement json) =>
        string.Join(',', json.EnumerateObject().Select(field => field.Name));

    private static IEnumerable<Guid> IdsOf(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(one => one.GetProperty("id").GetGuid());

    private async Task<(IdentityPerson Juana, Guid Business)> NewOwnerAsync()
    {
        var juana = app.People.Register("Juana", "Pérez");
        return (juana, await app.NewBusinessAsync(juana.Id, language: "es"));
    }

    private async Task<IReadOnlyList<Guid>> OpenAsync(IdentityPerson owner, Guid business)
    {
        using var client = app.Person(owner);
        return [.. IdsOf(await client.JsonAsync($"v1/businesses/{business}/owner-invitations"))];
    }

    private Task ExpireAsync(Guid invitation) =>
        app.ExecuteAsOwnerAsync(
            $"UPDATE businesses.owner_invitations SET expires_at = now() - interval '1 minute' WHERE id = '{invitation}'"
        );

    private async Task AssertIsOverAsync(Guid invitation, string token, HttpClient invited)
    {
        using var client = invited;
        using var nobody = app.Nobody();
        using var opened = await nobody.UseLinkAsync(token, "lookup");
        using var refused = await nobody.UseLinkAsync(token, "refusal");
        using var accepted = await client.AnswerAsync(invitation, "acceptance");

        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(IdsOf(await client.JsonAsync("v1/me/owner-invitations"))).IsEmpty();
    }
}
