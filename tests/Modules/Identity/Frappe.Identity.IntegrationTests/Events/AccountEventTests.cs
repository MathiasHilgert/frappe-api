using System.Text.Json;
using Frappe.Identity.Application.Recoveries.GiveAccountBack;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Identity.IntegrationTests.Events;

/// <summary>
/// What the rest of the platform hears of an account, from the first day to the day it is given back.
/// </summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class AccountEventTests(IdentityApp app)
{
    [Test]
    public async Task EveryModule_HearsWhatHappensToAnAccount_AndNothingPersonal()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        await ChangeAsync(person, new { givenName = "Tina" });
        await ChangeAsync(person, new { givenName = "Tina" });
        using var password = await person.Client.ChangePasswordAsync();
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        using var recovered = await client.ResetAsync(
            reset,
            await app.CodeAsync(person.Email, mails: 3),
            "una tercera frase"
        );
        var again = person with { Client = app.With(await recovered.TokenAsync()) };
        var email = RegistrationSteps.NewAddress();
        await app.MovedAsync(again, email);
        await app.SystemInNoTenant()
            .SendAsync<GiveAccountBack, Result>(
                new(
                    Email.Create(person.Email).Value,
                    OperatorNote.Create("Called").Value,
                    OperatorNote.Create("Eva").Value
                )
            );

        var events = await EventsAsync(person.Id);

        await Assert
            .That(events.Select(one => one.Name))
            .IsEquivalentTo([
                "account.registered",
                "legal_document.accepted",
                "legal_document.accepted",
                "account.profile_changed",
                "account.password_changed",
                "account.password_changed",
                "account.email_changed",
                "account.email_changed",
                "account.given_back",
            ]);
        var said = string.Join(' ', events.Select(one => one.Payload));
        var givenBack = JsonElement.Parse(events.Single(one => IsNamed(one, "account.given_back")).Payload);
        var taken = await app.ScalarAsOwnerAsync<DateTime>(
            $"SELECT confirmed_at FROM identity.email_changes WHERE subject_id = '{person.Id}'"
        );
        // The first change of address is the one that was undone, and the second one undoes it.
        var moved = events
            .Where(one => IsNamed(one, "account.email_changed"))
            .Select(one => MomentOf(JsonElement.Parse(one.Payload), "changedAt"))
            .ToList();
        await Assert.That(MomentOf(givenBack, "takenAt")).IsEqualTo(taken);
        await Assert.That(moved[0]).IsEqualTo(taken);
        await Assert.That(moved[1]).IsEqualTo(MomentOf(givenBack, "givenBackAt"));
        foreach (var personal in new[] { person.Email, email, "Tina", "Martina", "Eva", "Called" })
            await Assert.That(said).DoesNotContain(personal);
    }

    [Test]
    public async Task Event_NamesTheAccount_AsTheSessionsOfItsOwnerDo()
    {
        var person = await app.SignedUpAsync();

        var registered = (await EventsAsync(person.Id)).Single(one => IsNamed(one, "account.registered"));
        var payload = JsonElement.Parse(registered.Payload);

        await Assert.That(payload.GetProperty("accountId").GetGuid()).IsEqualTo(person.Id);
        await Assert
            .That(payload.EnumerateObject().Select(member => member.Name))
            .IsEquivalentTo(["accountId", "registeredAt"]);
    }

    [Test]
    public async Task Acceptance_SaysWhichVersionOfWhichDocument()
    {
        var person = await app.SignedUpAsync();

        var accepted = (await EventsAsync(person.Id))
            .Where(one => IsNamed(one, "legal_document.accepted"))
            .Select(one => JsonElement.Parse(one.Payload))
            .ToList();

        await Assert
            .That(accepted.Select(one => $"{one.GetProperty("document")} {one.GetProperty("version")}"))
            .IsEquivalentTo(["terms 0", "privacy 0"]);
        await Assert.That(accepted.All(one => one.GetProperty("accountId").GetGuid() == person.Id)).IsTrue();
        await Assert
            .That(accepted[0].GetProperty("acceptedAt").GetDateTimeOffset())
            .IsGreaterThan(TimeProvider.System.GetUtcNow().AddMinutes(-5));
    }

    [Test]
    public async Task PasswordChange_IsNoLaterThanTheSessionThatGoesOn()
    {
        var person = await app.SignedUpAsync();
        using var changed = await person.Client.ChangePasswordAsync();
        changed.EnsureSuccessStatusCode();

        var said = (await EventsAsync(person.Id)).Single(one => IsNamed(one, "account.password_changed"));
        var proven = await app.ScalarAsOwnerAsync<DateTime>(
            $"SELECT proven_at FROM identity.sessions WHERE subject_id = '{person.Id}'"
        );

        // Whoever ends what is older than the change must not end this one.
        await Assert
            .That(JsonElement.Parse(said.Payload).GetProperty("changedAt").GetDateTimeOffset().UtcDateTime)
            .IsEqualTo(proven);
    }

    [Test]
    public async Task RecoveredPassword_IsToldWithTheMomentThatIsKept()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        using var recovered = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 2));
        recovered.EnsureSuccessStatusCode();

        var said = (await EventsAsync(person.Id)).Single(one => IsNamed(one, "account.password_changed"));
        var kept = await app.ScalarAsOwnerAsync<DateTime>(
            $"SELECT changed_at FROM identity.passwords WHERE id = '{person.Id}'"
        );
        await Assert.That(MomentOf(JsonElement.Parse(said.Payload), "changedAt")).IsEqualTo(kept);
    }

    private static bool IsNamed((string Name, string Payload) one, string name) =>
        string.Equals(one.Name, name, StringComparison.Ordinal);

    private static DateTime MomentOf(JsonElement payload, string name) =>
        payload.GetProperty(name).GetDateTimeOffset().UtcDateTime;

    private static async Task ChangeAsync(SessionSteps.Person person, object change)
    {
        using var response = await person.Client.PatchAsJsonAsync(RegistrationSteps.At("v1/me"), change);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>The public ones, once all of them left for the broker.</summary>
    private async Task<IReadOnlyList<(string Name, string Payload)>> EventsAsync(Guid account)
    {
        var mine =
            $"FROM identity.outbox_messages WHERE aggregate_id = '{account}' AND subject NOT LIKE '%._internal.%'";
        await FrappeApp.WaitUntilAsync(
            async () => await app.ScalarAsOwnerAsync<long>($"SELECT count(*) {mine} AND published_at IS NULL") == 0,
            "every event is published"
        );
        var rows = await app.ScalarAsOwnerAsync<string>(
            $"SELECT json_agg(json_build_array(subject, payload, tenant_id, locale) ORDER BY id)::text {mine}"
        );
        return
        [
            .. JsonElement
                .Parse(rows!)
                .EnumerateArray()
                .Select(row =>
                    row[2].ValueKind == JsonValueKind.Null && row[3].ValueKind == JsonValueKind.Null
                        ? (row[0].GetString()!["frappe.identity.".Length..^".v1".Length], row[1].GetString()!)
                        : throw new InvalidOperationException("An event of an account names a business or a language.")
                ),
        ];
    }
}
