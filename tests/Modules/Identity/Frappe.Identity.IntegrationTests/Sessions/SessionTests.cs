using System.Net;
using System.Text.Json;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TUnit.Assertions.Enums;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>How long a session lasts, and who closes it.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class SessionTests(IdentityApp app)
{
    private const string Phone = "Mozilla/5.0 (iPhone; CPU iPhone OS 19_1 like Mac OS X) Version/19.1 Safari/604.1";
    private const string Laptop = "Mozilla/5.0 (Windows NT 10.0) Chrome/143.0.0.0 Safari/537.36";

    [Test]
    public async Task TokenOfARequest_IsCounted_ByWhetherItIsGood()
    {
        var person = await app.SignedUpAsync();
        var token = person.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        await using var scope = app.Services.CreateAsyncScope();
        var authenticator = scope.ServiceProvider.GetRequiredService<IAuthenticator>();
        using MetricRecorder tokens = new("frappe.identity.tokens");

        var good = await authenticator.AuthenticateAsync(new("Bearer", token), CancellationToken.None);
        var bad = await authenticator.AuthenticateAsync(new("Bearer", "nonsense"), CancellationToken.None);

        await Assert.That(good!.SubjectId).IsEqualTo(person.Id.ToString("D"));
        await Assert.That(bad).IsNull();
        await Assert
            .That(tokens.Measurements.Select(one => one.Labels["frappe.identity.token.good"]))
            .IsEquivalentTo(["True", "False"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task List_SaysTheDeviceAndTheLastUse_AndWhichOneAsks()
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);
        using var laptop = await app.SignedInAsync(person, Laptop);

        var sessions = await phone.SessionsAsync();

        var devices = sessions.Select(session =>
            $"{session.GetProperty("device")} {session.GetProperty("method")} {session.GetProperty("isCurrent")}"
        );
        await Assert
            .That(devices)
            .IsEquivalentTo(["Safari, iPhone password True", "Chrome, Windows password False", " emailCode False"]);
        await Assert
            .That(sessions[0].EnumerateObject().Select(member => member.Name))
            .IsEquivalentTo(["id", "device", "method", "openedAt", "lastUsedAt", "isCurrent"]);
    }

    [Test]
    public async Task SessionThatIsClosed_StopsWorkingOnItsNextRequest()
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);
        var id = Id((await phone.SessionsAsync()).Single(session => session.GetProperty("isCurrent").GetBoolean()));

        using var closed = await person.Client.DeleteAsync(RegistrationSteps.At($"v1/me/sessions/{id}"));

        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await phone.IsSignedInAsync()).IsFalse();
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task SigningOut_ClosesTheSessionThatAsks_AndNoOther()
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);

        using var closed = await phone.DeleteAsync(RegistrationSteps.At("v1/me/sessions/current"));

        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await phone.IsSignedInAsync()).IsFalse();
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task ClosingTheOthers_LeavesTheOneThatAsks_AndThoseOfOtherPeople()
    {
        var (person, stranger) = (await app.SignedUpAsync(), await app.SignedUpAsync());
        using var phone = await app.SignedInAsync(person, Phone);
        using var laptop = await app.SignedInAsync(person, Laptop);

        using var closed = await laptop.DeleteAsync(RegistrationSteps.At("v1/me/sessions"));

        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await laptop.IsSignedInAsync()).IsTrue();
        await Assert.That(await phone.IsSignedInAsync()).IsFalse();
        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
        await Assert.That(await stranger.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task SessionOfSomebodyElse_IsNotFound_AndGoesOn()
    {
        var (person, stranger) = (await app.SignedUpAsync(), await app.SignedUpAsync());
        var id = Id((await person.Client.SessionsAsync())[0]);

        using var refused = await stranger.Client.DeleteAsync(RegistrationSteps.At($"v1/me/sessions/{id}"));

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    [Arguments("last_used_at = now() - interval '7 days'")]
    [Arguments("opened_at = now() - interval '30 days'")]
    public async Task SessionThatIsOver_NoLongerWorks_NorIsListed(string change)
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.sessions SET {change} WHERE subject_id = '{person.Id}' AND method = 'email_code'"
        );

        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
        await Assert.That((await phone.SessionsAsync()).Count).IsEqualTo(1);
    }

    [Test]
    public async Task SessionOpenedBeforeTheyAllClosed_NoLongerWorks()
    {
        var person = await app.SignedUpAsync();

        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.subjects SET sessions_valid_from = now() + interval '1 second' WHERE id = '{person.Id}'"
        );

        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
    }

    [Test]
    public async Task SessionProvenBeforeTheyAllClosed_IsNotListedEither()
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE identity.sessions SET proven_at = proven_at - interval '1 hour'
            WHERE subject_id = '{person.Id}' AND method = 'email_code';
            UPDATE identity.subjects SET sessions_valid_from = sessions_valid_from - interval '1 minute'
            WHERE id = '{person.Id}'
            """
        );

        await Assert.That((await phone.SessionsAsync()).Count).IsEqualTo(1);
    }

    [Test]
    public async Task List_StartsWithTheOneUsedLast()
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.sessions SET last_used_at = now() - interval '2 minutes' WHERE subject_id = '{person.Id}' AND method = 'password'"
        );

        var methods = (await phone.SessionsAsync()).Select(session => session.GetProperty("method").GetString()!);

        await Assert.That(string.Join(" ", methods)).IsEqualTo("emailCode password");
    }

    [Test]
    public async Task ClosingTheSameSessionTwiceAtOnce_IsNoConflict()
    {
        var person = await app.SignedUpAsync();
        using var phone = await app.SignedInAsync(person, Phone);
        var id = Id((await phone.SessionsAsync()).Single(session => session.GetProperty("isCurrent").GetBoolean()));

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => person.Client.DeleteAsync(RegistrationSteps.At($"v1/me/sessions/{id}")))
        );
        var statuses = answers.Select(answer => answer.StatusCode).ToArray();
        foreach (var answer in answers)
            answer.Dispose();

        await Assert.That(statuses.Count(status => status == HttpStatusCode.NoContent)).IsEqualTo(1);
        await Assert.That(statuses.Count(status => status == HttpStatusCode.NotFound)).IsEqualTo(3);
    }

    /// <summary>
    /// The trigger stays, since it looks at this person alone: to drop it waits for whoever holds a session in another test, and
    /// every reader waits behind it.
    /// </summary>
    [Test]
    public async Task ManyRequestsAtOnce_WriteTheLastUseOnce()
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE identity.sessions SET last_used_at = now() - interval '1 hour' WHERE subject_id = '{person.Id}';
            CREATE SEQUENCE public.uses;
            CREATE FUNCTION public.count_use() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER AS $$
            BEGIN PERFORM nextval('public.uses'); RETURN NEW; END $$;
            CREATE TRIGGER count_use BEFORE UPDATE ON identity.sessions FOR EACH ROW
              WHEN (NEW.subject_id = '{person.Id}') EXECUTE FUNCTION public.count_use();
            """
        );

        var answers = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => person.Client.IsSignedInAsync()));

        await Assert.That(answers.All(answer => answer)).IsTrue();
        await Assert.That(await app.ScalarAsOwnerAsync<long>("SELECT last_value FROM public.uses")).IsEqualTo(1);
        await Assert.That(await app.ScalarAsOwnerAsync<bool>("SELECT is_called FROM public.uses")).IsTrue();
    }

    [Test]
    public async Task SessionThatSomebodyHolds_IsUsedMeanwhile_AndWrittenByTheNextRequest()
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.sessions SET last_used_at = now() - interval '1 hour' WHERE subject_id = '{person.Id}'"
        );

        await using (NpgsqlConnection holder = new(app.OwnerConnectionString))
        {
            await holder.OpenAsync();
            await using var transaction = await holder.BeginTransactionAsync();
            await using NpgsqlCommand hold = new(
                "SELECT 1 FROM identity.sessions WHERE subject_id = $1 FOR UPDATE",
                holder,
                transaction
            );
            hold.Parameters.Add(new() { Value = person.Id });
            await hold.ExecuteNonQueryAsync();

            await Assert.That(await person.Client.IsSignedInAsync().WaitAsync(TimeSpan.FromSeconds(10))).IsTrue();
            await Assert.That(await IsRecentAsync(person.Id)).IsFalse();
        }

        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
        await Assert.That(await IsRecentAsync(person.Id)).IsTrue();
    }

    [Test]
    public async Task UsingASession_KeepsItAlive_AndWritesOnceInAWhile()
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.sessions SET last_used_at = now() - interval '6 days' WHERE subject_id = '{person.Id}'"
        );

        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
        var first = await LastUseAsync(person.Id);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();

        await Assert.That(await LastUseAsync(person.Id)).IsEqualTo(first);
        await Assert.That(await IsRecentAsync(person.Id)).IsTrue();
    }

    [Test]
    [Arguments("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [Arguments("alice")]
    public async Task TokenNobodyGave_IsRefused_EvenWhereNoneIsNeeded(string token)
    {
        using var client = app.With(token);

        using var own = await client.GetAsync(RegistrationSteps.At("v1/me/sessions"));
        using var open = await client.GetAsync(RegistrationSteps.At("v1/legal-documents"));

        await Assert.That(own.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(open.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static Guid Id(JsonElement session) => session.GetProperty("id").GetGuid();

    private Task<DateTime> LastUseAsync(Guid subject) =>
        app.ScalarAsOwnerAsync<DateTime>($"SELECT last_used_at FROM identity.sessions WHERE subject_id = '{subject}'");

    private Task<bool> IsRecentAsync(Guid subject) =>
        app.ScalarAsOwnerAsync<bool>(
            $"SELECT last_used_at > now() - interval '1 minute' FROM identity.sessions WHERE subject_id = '{subject}'"
        );
}
