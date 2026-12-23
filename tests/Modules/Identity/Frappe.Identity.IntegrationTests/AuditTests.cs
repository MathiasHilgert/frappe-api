using System.Globalization;
using System.Text.Json;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Testing;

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
    public async Task WhoeverComesIn_IsThemselves_AndWhatTheyDidThereIsKeptAYear()
    {
        var person = await app.SignedUpAsync();
        using var session = await app.SignedInAsync(person, "Mozilla/5.0 (Windows NT 10.0) Chrome/120.0");
        using var closed = await session.DeleteAsync(RegistrationSteps.At("v1/me/sessions/current"));
        closed.EnsureSuccessStatusCode();

        var told = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(concat_ws('|', entry.stream, kind, result, action, actor_name IS NOT NULL, target.type, target.change), ',' ORDER BY entry.occurred_at)
            FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target ON target.entry_id = entry.id
            WHERE actor_id = '{person.Id}' AND target.type = 'identity.session'
            """
        );

        await Assert
            .That(told!.Split(','))
            .IsEquivalentTo([
                "activity|change|success|identity.confirm_registration|t|identity.session|created",
                "access|session|success|identity.sign_in_with_password|t|identity.session|created",
                "access|session|success|identity.close_session|t|identity.session|deleted",
            ]);
        var initiators = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(DISTINCT concat_ws(':', initiator_type, initiator_id), ',') FROM identity.outbox_messages WHERE initiator_id = '{person.Id}'"
        );
        await Assert.That(initiators).IsEqualTo($"person:{person.Id}");
    }

    [Test]
    public async Task FailureToComeIn_SaysTheAccountWhenThereIsOne_AndNeverTheAddressTheyTyped()
    {
        var person = await app.SignedUpAsync();
        var nobody = RegistrationSteps.NewAddress();
        using var client = app.Http();
        client.DefaultRequestHeaders.Add(ConnectsFrom.Header, "198.51.100.23");

        using var wrong = await client.SignInAsync(person.Email, "otra frase cualquiera");
        using var unknown = await client.SignInAsync(nobody, RegistrationSteps.Password);
        using var malformed = await client.SignInAsync("ana", string.Empty);

        var (first, known) = await FailureAsync(wrong);
        var (second, stranger) = await FailureAsync(unknown);
        await Assert.That(known).IsEqualTo($"access|session|failure|anonymous||identity.subject:{person.Id}");
        await Assert.That(stranger).IsEqualTo("access|session|failure|anonymous||");
        await Assert.That(await app.OriginOfAsync(first, tenant: null)).IsEqualTo("198.51.100.23|none");
        await Assert.That(await app.OriginOfAsync(second, tenant: null)).IsEqualTo("198.51.100.23|none");
        foreach (var entry in (Guid[])[first, second])
        {
            var whole = await app.ScalarAsAuditorAsync<string>(
                $"SELECT row_to_json(entry)::text FROM platform.audit_entries AS entry WHERE id = '{entry}'"
            );
            await Assert.That(whole).DoesNotContain(person.Email);
            await Assert.That(whole).DoesNotContain(nobody);
        }

        await Assert.That(await CountOfAsync(malformed)).IsEqualTo(0);
    }

    [Test]
    public async Task WrongCodeOfAReset_IsAFailureToComeIn_AndTheRightOneIsAChangeOfThePassword()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        // Of its own: the ones of nobody are the same from one address, and only the first are written.
        client.DefaultRequestHeaders.Add(ConnectsFrom.Header, "198.51.100.24");
        var reset = await client.ForgottenAsync(person.Email);
        var ofNobody = await client.ForgottenAsync(RegistrationSteps.NewAddress(PatientAllowance.Prefix));
        var code = await app.CodeAsync(person.Email, mails: 2);

        using var wrong = await client.ResetAsync(reset, RegistrationSteps.Wrong(code));
        using var unknown = await client.ResetAsync(ofNobody, "000000");
        using var none = await client.ResetAsync(Guid.NewGuid(), "000000");
        using var leaked = await client.ResetAsync(reset, code, LeaksServer.Leaked);
        using var right = await client.ResetAsync(reset, code);
        right.EnsureSuccessStatusCode();

        var (_, known) = await FailureAsync(wrong);
        var (_, stranger) = await FailureAsync(unknown);
        await Assert.That(known).IsEqualTo($"access|session|failure|anonymous||identity.subject:{person.Id}");
        await Assert.That(stranger).IsEqualTo("access|session|failure|anonymous||");

        // There is no reset to try, and a password that is refused is no try: the code was not looked at.
        await Assert.That(await CountOfAsync(none)).IsEqualTo(0);
        await Assert.That(await CountOfAsync(leaked)).IsEqualTo(0);

        var changed = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(concat_ws('|', stream, kind, result), ',') FROM platform.audit_entries WHERE actor_id = '{person.Id}' AND action = 'identity.confirm_password_reset'"
        );
        await Assert.That(changed).IsEqualTo("activity|change|success");
    }

    [Test]
    public async Task ResetThatIsSpent_StillSaysWhichAccountIsTried()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.password_resets SET code_tries = ARRAY(SELECT gen_random_uuid() FROM generate_series(1, 5)) WHERE id = '{reset}'"
        );

        using var spent = await client.ResetAsync(reset, "000000");
        using var again = await client.ResetAsync(reset, "000000");

        await Assert.That(await spent.CodeOfProblemAsync()).IsEqualTo("identity.code.spent");
        var (_, told) = await FailureAsync(again);
        await Assert.That(told).IsEqualTo($"access|session|failure|anonymous||identity.subject:{person.Id}");
    }

    [Test]
    public async Task ProofThatFails_IsOfWhoeverHoldsTheSession()
    {
        var person = await app.SignedUpAsync();

        using var failed = await person.Client.PostAsJsonAsync(
            RegistrationSteps.At("v1/me/sessions/current/reauthentication/password"),
            new { password = "otra frase cualquiera" }
        );

        var (_, told) = await FailureAsync(failed);
        await Assert.That(told).IsEqualTo($"access|session|failure|person|{person.Id}|");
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

    /// <summary>The trace of a request is the correlation of its entry.</summary>
    private static async Task<string> TraceOfAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("traceId").GetString()!;

    private async Task<(Guid Id, string Told)> FailureAsync(HttpResponseMessage response)
    {
        var told = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT concat(id, '|', stream, '|', kind, '|', result, '|', actor_type, '|', actor_id, '|',
              (SELECT string_agg(concat(type, ':', target.id, change), ',') FROM platform.audit_targets AS target WHERE entry_id = entry.id))
            FROM platform.audit_entries AS entry WHERE correlation_id = '{await TraceOfAsync(response)}'
            """
        );
        var end = told!.IndexOf('|', StringComparison.Ordinal);
        return (Guid.Parse(told[..end], CultureInfo.InvariantCulture), told[(end + 1)..]);
    }

    private async Task<long> CountOfAsync(HttpResponseMessage response) =>
        await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries WHERE correlation_id = '{await TraceOfAsync(response)}'"
        );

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
