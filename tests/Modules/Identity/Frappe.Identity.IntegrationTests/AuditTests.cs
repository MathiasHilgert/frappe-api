using System.Globalization;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;

namespace Frappe.Identity.IntegrationTests;

/// <summary>What the audit writes of people: what they did, and nothing that lets somebody in or says who they are.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class AuditTests(IdentityApp app)
{
    [Test]
    public async Task EveryStepOfAnAccount_IsRecorded_WithNoSecretAndNothingPersonal()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        var moved = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var changed = await person.Client.ChangePasswordAsync();
        changed.EnsureSuccessStatusCode();
        await app.MovedAsync(person, moved);

        var secrets = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(encode(token_hash, 'hex') || '|' || encode(token_hash, 'base64'), '|') || '|' || (SELECT hash FROM identity.passwords WHERE id = '{person.Id}')
            FROM identity.sessions WHERE subject_id = '{person.Id}'
            """
        );
        var entries = await AuditAsync(person.Id);

        await Assert.That(entries).Contains("identity.confirm_registration");
        await Assert.That(entries).Contains("identity.change_password");
        await Assert.That(entries).Contains("""{"code": "password.hash", "hidden": "secret"}""");
        await Assert.That(entries).Contains("""{"code": "account.email", "hidden": "personal"}""");
        await Assert.That(entries).DoesNotContain("Martina");
        await Assert.That(entries).DoesNotContain("Gómez");
        await Assert.That(entries).DoesNotContain(person.Email);
        await Assert.That(entries).DoesNotContain(moved);
        foreach (var secret in secrets!.Split('|'))
            await Assert.That(entries!.Contains(secret, StringComparison.OrdinalIgnoreCase)).IsFalse();
    }

    [Test]
    public async Task SessionThatIsClosed_IsRecorded_ByWhoeverClosedIt()
    {
        var person = await app.SignedUpAsync();
        using var other = await app.SignedInAsync(person, "Mozilla/5.0 (Windows NT 10.0) Chrome/120.0");
        var closed = (await person.Client.SessionsAsync())
            .Single(session => !session.GetProperty("isCurrent").GetBoolean())
            .GetProperty("id")
            .GetGuid();

        using var response = await person.Client.DeleteAsync(RegistrationSteps.At($"v1/me/sessions/{closed}"));
        response.EnsureSuccessStatusCode();

        var told = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(concat_ws('|', target.type, target.change, entry.actor_type, entry.actor_id), ',')
            FROM platform.audit_targets AS target JOIN platform.audit_entries AS entry ON entry.id = target.entry_id
            WHERE target.id = '{closed}' AND target.change = 'deleted'
            """
        );
        await Assert.That(told).IsEqualTo($"identity.session|deleted|person|{person.Id}");
    }

    [Test]
    public async Task RequestOfAnybody_LeavesNothingInTheAudit()
    {
        using var client = app.Http();
        var registration = await client.RegisteredAsync(RegistrationSteps.NewAddress());

        var told = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_targets WHERE id = '{registration}'"
        );

        await Assert.That(told).IsEqualTo(0);
    }

    /// <summary>Every entry about a person or by them, whole.</summary>
    private Task<string?> AuditAsync(Guid person) =>
        app.ScalarAsAuditorAsync<string>(
            string.Create(
                CultureInfo.InvariantCulture,
                $"""
                SELECT string_agg(row_to_json(entry)::text || ' ' || (SELECT string_agg(concat_ws(' ', type, id, name, change, fields::text), ' ') FROM platform.audit_targets WHERE entry_id = entry.id), ' ')
                FROM platform.audit_entries AS entry
                WHERE actor_id = '{person}' OR id IN (SELECT entry_id FROM platform.audit_targets WHERE id = '{person}')
                """
            )
        );
}
