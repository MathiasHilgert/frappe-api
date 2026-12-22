using Frappe.Identity.Application.Recoveries.GiveAccountBack;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>Two replicas never have quite the same time, and which sessions end cannot depend on it.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class ReplicaClockTests(IdentityApp app)
{
    private const string Laptop = "Mozilla/5.0 (Windows NT 10.0) Chrome/143.0.0.0 Safari/537.36";

    [Test]
    public async Task SessionOfAReplicaAhead_EndsWhenThePasswordChanges()
    {
        var person = await app.SignedUpAsync();
        using var ahead = await AheadAsync(person);

        using var changed = await person.Client.ChangePasswordAsync();
        changed.EnsureSuccessStatusCode();

        await Assert.That(await ahead.IsSignedInAsync()).IsFalse();
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task SessionOfAReplicaAhead_EndsWhenTheAccountIsRecovered()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var ahead = await AheadAsync(person);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);

        using var recovered = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 2));
        using var owner = app.With(await recovered.TokenAsync());

        await Assert.That(await ahead.IsSignedInAsync()).IsFalse();
        await Assert.That(await owner.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task SessionOfAReplicaAhead_EndsWhenTheAccountIsGivenBack()
    {
        var person = await app.SignedUpAsync();
        using var ahead = await AheadAsync(person);
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        var given = await app.SystemInNoTenant()
            .SendAsync<GiveAccountBack, Result>(
                new(
                    Email.Create(person.Email).Value,
                    OperatorNote.Create("Called").Value,
                    OperatorNote.Create("Eva").Value
                )
            );

        await Assert.That(given.Error).IsNull();
        await Assert.That(await ahead.IsSignedInAsync()).IsFalse();
    }

    [Test]
    public async Task SessionOpenedAfterAReplicaAheadEndedTheRest_Works()
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.subjects SET sessions_valid_from = now() + interval '1 minute' WHERE id = '{person.Id}'"
        );

        using var opened = await app.SignedInAsync(person, Laptop);

        await Assert.That(await opened.IsSignedInAsync()).IsTrue();
    }

    /// <summary>A session that a replica whose clock is a minute ahead opened.</summary>
    private async Task<HttpClient> AheadAsync(SessionSteps.Person person)
    {
        var client = await app.SignedInAsync(person, Laptop);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.sessions SET proven_at = now() + interval '1 minute' WHERE subject_id = '{person.Id}' AND device IS NOT NULL"
        );
        return client;
    }
}
