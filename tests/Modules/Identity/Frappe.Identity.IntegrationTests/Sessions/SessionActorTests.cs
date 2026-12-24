using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>A session says who acts, for whoever writes down what they do.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class SessionActorTests(IdentityApp app)
{
    [Test]
    public async Task Session_NamesItsPerson_AsTheyCallThemselvesNow()
    {
        var person = await app.SignedUpAsync();
        var before = await ActorAsync(person);

        using var changed = await person.Client.PatchAsJsonAsync(
            RegistrationSteps.At("v1/me"),
            new { givenName = "Tina", familyName = string.Empty }
        );
        changed.EnsureSuccessStatusCode();
        var after = await ActorAsync(person);

        await Assert.That(before.Reference).IsEqualTo(new ActorReference(Actor.PersonType, person.Id.ToString("D")));
        await Assert.That(before.Name).IsEqualTo("Martina Gómez");
        await Assert.That(after.Name).IsEqualTo("Tina");
    }

    [Test]
    public async Task SubjectWithNoAccount_StillActs_WithNoName()
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync($"DELETE FROM identity.accounts WHERE id = '{person.Id}'");

        var actor = await ActorAsync(person);

        await Assert.That(actor).IsEqualTo(Actor.Person(person.Id.ToString("D"), name: null));
    }

    [Test]
    [Arguments("k9:AAAA")]
    [Arguments("k1:not base 64")]
    [Arguments("k1:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task NameThatCannotBeRead_KeepsNobodyOut(string stored)
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync($"UPDATE identity.accounts SET given_name = '{stored}' WHERE id = '{person.Id}'");

        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
        await Assert.That(await ActorAsync(person)).IsEqualTo(Actor.Person(person.Id.ToString("D"), "Gómez"));
    }

    [Test]
    public async Task Principal_NeverShowsTheName()
    {
        var person = await app.SignedUpAsync();

        await Assert.That((await PrincipalAsync(person)).ToString()!).DoesNotContain("Martina");
    }

    private async Task<Actor> ActorAsync(SessionSteps.Person person) => (await PrincipalAsync(person)).Actor;

    private async Task<ICurrentPrincipal> PrincipalAsync(SessionSteps.Person person)
    {
        var token = person.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        var sessions = app
            .Services.GetServices<IAuthenticator>()
            .Single(one => string.Equals(one.Scheme, "Bearer", StringComparison.Ordinal));
        return (await sessions.AuthenticateAsync(new Credential("Bearer", token), CancellationToken.None))!;
    }
}
