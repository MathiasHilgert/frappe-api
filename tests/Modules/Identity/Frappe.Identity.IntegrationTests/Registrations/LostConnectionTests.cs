using System.Net;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Recoveries.GiveAccountBack;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>
/// The connection to the database is lost once, on the write that matters, and the platform runs the request again.
/// Nobody is told to wait, or that their code is spent, for something they did once.
/// </summary>
[ClassDataSource<LostConnectionApp>(Shared = SharedType.PerClass)]
[NotInParallel]
public sealed class LostConnectionTests(LostConnectionApp app)
{
    /// <summary>A test whose answer was never lost proves nothing, however it ends.</summary>
    [After(Test)]
    public async Task EveryAnswerToLose_WasLost() => await Assert.That(app.IsStillToLose).IsFalse();

    [Test]
    public async Task Registration_GoesOn_AndTheCodeIsSentOnce()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        await LoseOnceAsync("registrations", "INSERT");

        using var answer = await client.RegisterAsync(email);

        await Assert.That(await WasLostAsync()).IsTrue();
        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That((await app.MailsAsync(email)).Count).IsEqualTo(1);
    }

    /// <summary>The account was made, and by then the address has one: it is theirs, and they are not told to sign in.</summary>
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task InvitedPersonWhoseAnswerIsLost_IsSignedIn(int commit)
    {
        var token = app.LinkTo(RegistrationSteps.NewAddress());
        using var client = app.Http();
        app.LoseTheAnswerOf(commit);

        using var answer = await client.RegisterInvitedAsync(token);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Created);
        using var signedIn = app.With(await answer.TokenAsync());
        await Assert.That(await signedIn.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task LastTry_WithTheRightCode_OpensTheSession()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);
        for (var index = 0; index < 4; index++)
        {
            using var wrong = await client.ConfirmAsync(registration, RegistrationSteps.Wrong(code));
            await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        }

        await LoseOnceAsync("subjects", "INSERT");
        using var confirmed = await client.ConfirmAsync(registration, code);

        await Assert.That(await WasLostAsync()).IsTrue();
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task LastTryWhoseAnswerIsLost_IsCountedOnce_AndOpensTheSession()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);
        for (var index = 0; index < 4; index++)
        {
            using var wrong = await client.ConfirmAsync(registration, RegistrationSteps.Wrong(code));
            await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        }

        app.LoseTheAnswerOf(commit: 1);
        using var confirmed = await client.ConfirmAsync(registration, code);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var tries = await app.ScalarAsOwnerAsync<int>(
            $"SELECT cardinality(code_tries) FROM identity.registrations WHERE id = '{registration}'"
        );
        await Assert.That(tries).IsEqualTo(5);
    }

    [Test]
    public async Task PasswordOfARegistrationThatLanded_IsNotJudgedAgain()
    {
        var password = LeaksServer.LeakedLater();
        using var client = app.Http();
        app.LoseTheAnswerOf(commit: 1);

        using var landed = await client.RegisterAsync(RegistrationSteps.NewAddress(), password);
        using var another = await client.RegisterAsync(RegistrationSteps.NewAddress(), password);

        await Assert.That(landed.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await another.CodeOfProblemAsync()).IsEqualTo("identity.password.leaked");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task CodeAskedFor_IsMeasuredOnce_WhetherTheWriteLandedOrNot(bool lands)
    {
        using var client = app.Http();
        using MetricRecorder codes = new("frappe.identity.codes", everywhere: true);

        await LoseAsync("INSERT");
        var registration = await client.RegisteredAsync(RegistrationSteps.NewAddress(PatientAllowance.Prefix));
        var asked = codes.Measurements.Count;
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.registrations SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{registration}'"
        );
        await LoseAsync("UPDATE");
        using var again = await client.AskAgainAsync(registration);

        await Assert.That(asked).IsEqualTo(1);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(codes.Measurements.Count).IsEqualTo(2);

        async Task LoseAsync(string write)
        {
            if (lands)
                app.LoseTheAnswerOf(commit: 1);
            else
                await LoseOnceAsync("registrations", write);
        }
    }

    [Test]
    public async Task TryWhoseAnswerIsLost_IsCountedOnce_AmongTheWrongOnesOfTheAddress()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            // One is left: counted twice, the right code would be refused.
            var failures = scope.ServiceProvider.GetRequiredService<ICodeFailures>();
            for (var index = 0; index < 19; index++)
                await failures.CountAsync(Email.Create(email).Value, CancellationToken.None);
        }

        app.LoseTheAnswerOf(commit: 1);
        using var confirmed = await client.ConfirmAsync(registration, code);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task RegistrationWhoseAnswerIsLost_IsMadeOnce()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        app.LoseTheAnswerOf(commit: 1);

        var registration = await client.RegisteredAsync(email);
        using var confirmed = await client.ConfirmAsync(registration, await app.CodeAsync(email));

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That((await app.MailsAsync(email)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task SessionWhoseAnswerIsLost_IsGiven_AndNoOtherIsLeftOpen()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);

        // The first commit is the one of the try; the second one makes the account and its session.
        app.LoseTheAnswerOf(commit: 2);
        using var confirmed = await client.ConfirmAsync(registration, code);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var sessions = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.sessions WHERE subject_id = '{registration}'"
        );
        await Assert.That(sessions).IsEqualTo(1);
    }

    [Test]
    public async Task PasswordWhoseAnswerIsLost_IsChangedOnce_AndToldOnce()
    {
        var person = await app.SignedUpAsync();

        app.LoseTheAnswerOf(commit: 1);
        using var changed = await person.Client.ChangePasswordAsync();

        // What asks for the mail commits with the password.
        var asked = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.outbox_messages WHERE payload LIKE '%{person.Id}%' AND subject LIKE '%password_changed'"
        );
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(asked).IsEqualTo(1);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task AddressWhoseAnswerIsLost_IsChanged_AndTheOldOneToldOnce()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);

        // The first commit is the one of the try; the second one moves the account.
        app.LoseTheAnswerOf(commit: 2);
        using var confirmed = await person.Client.ConfirmEmailAsync(change, code);
        using var again = await person.Client.ConfirmEmailAsync(change, code);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await app.MailsAsync(person.Email, count: 2)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task AccountGivenBack_WhoseAnswerIsLost_IsTold_AsDone()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        app.LoseTheAnswerOf(commit: 1);
        var outcome = await app.SystemInNoTenant()
            .SendAsync<GiveAccountBack, Result>(
                new(
                    Email.Create(person.Email).Value,
                    OperatorNote.Create("Called").Value,
                    OperatorNote.Create("Eva").Value
                )
            );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        var recorded = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.account_recoveries WHERE subject_id = '{person.Id}'"
        );
        await Assert.That(recorded).IsEqualTo(1);
    }

    [Test]
    public async Task PersonWhoIsSignedIn_NoticesNothing()
    {
        var person = await app.SignedUpAsync();
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();

        for (var index = 0; index < 5; index++)
        {
            await app.ExecuteAsOwnerAsync(
                $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE usename = '{FrappeApp.RuntimeRole}'"
            );
            await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
        }
    }

    [Test]
    public async Task ResetWhoseTryLosesItsAnswer_IsCountedOnce_AndItsPasswordIsNotJudgedAgain()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 2);
        for (var index = 0; index < 4; index++)
        {
            using var wrong = await client.ResetAsync(reset, RegistrationSteps.Wrong(code));
            await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        }

        // The first commit is the one that reads whose reset it is; the second one is of the try.
        app.LoseTheAnswerOf(commit: 2);
        using var confirmed = await client.ResetAsync(reset, code, LeaksServer.LeakedLater());

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task PasswordThatLanded_IsNotJudgedAgain()
    {
        var person = await app.SignedUpAsync();

        app.LoseTheAnswerOf(commit: 1);
        using var changed = await person.Client.ChangePasswordAsync(LeaksServer.LeakedLater());

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ResetAskedFor_IsMeasuredOnce_WhetherTheWriteLandedOrNot(bool lands)
    {
        using var client = app.Http();
        using MetricRecorder codes = new("frappe.identity.codes", everywhere: true);

        await LoseAsync("INSERT");
        var reset = await client.ForgottenAsync(RegistrationSteps.NewAddress(PatientAllowance.Prefix));
        var asked = codes.Measurements.Count;
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.password_resets SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{reset}'"
        );
        await LoseAsync("UPDATE");
        using var again = await client.PostAsync(
            RegistrationSteps.At($"v1/password-resets/{reset}/codes"),
            content: null
        );

        await Assert.That(asked).IsEqualTo(1);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(codes.Measurements.Count).IsEqualTo(2);

        async Task LoseAsync(string write)
        {
            if (lands)
                app.LoseTheAnswerOf(commit: 1);
            else
                await LoseOnceAsync("password_resets", write);
        }
    }

    [Test]
    public async Task ChangeOfAddressWhoseTryLosesItsAnswer_IsCountedOnce()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        for (var index = 0; index < 4; index++)
        {
            using var wrong = await person.Client.ConfirmEmailAsync(change, RegistrationSteps.Wrong(code));
            await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        }

        app.LoseTheAnswerOf(commit: 1);
        using var confirmed = await person.Client.ConfirmEmailAsync(change, code);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ChangeOfAddressAskedFor_IsMeasuredOnce_WhetherTheWriteLandedOrNot(bool lands)
    {
        var person = await app.SignedUpAsync();
        using MetricRecorder codes = new("frappe.identity.codes", everywhere: true);

        await LoseAsync("INSERT");
        var change = await person.Client.AskedForAsync(RegistrationSteps.NewAddress(PatientAllowance.Prefix));
        var asked = codes.Measurements.Count;
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.email_changes SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{change}'"
        );
        await LoseAsync("UPDATE");
        using var again = await person.Client.PostAsync(
            RegistrationSteps.At($"v1/me/email-changes/{change}/codes"),
            content: null
        );

        await Assert.That(asked).IsEqualTo(1);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(codes.Measurements.Count).IsEqualTo(2);

        async Task LoseAsync(string write)
        {
            if (lands)
                app.LoseTheAnswerOf(commit: 1);
            else
                await LoseOnceAsync("email_changes", write);
        }
    }

    /// <summary>The database ends the connection of the first write of that kind.</summary>
    private Task LoseOnceAsync(string table, string write) =>
        app.ExecuteAsOwnerAsync(
            $"""
            DROP SEQUENCE IF EXISTS public.lost;
            CREATE SEQUENCE public.lost;
            CREATE OR REPLACE FUNCTION public.lose_once() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER AS $$
            BEGIN
              IF nextval('public.lost') = 1 THEN PERFORM pg_terminate_backend(pg_backend_pid()); END IF;
              RETURN NEW;
            END $$;
            CREATE OR REPLACE TRIGGER lose_once BEFORE {write} ON identity.{table}
              FOR EACH ROW EXECUTE FUNCTION public.lose_once();
            """
        );

    private async Task<bool> WasLostAsync() =>
        await app.ScalarAsOwnerAsync<long>("SELECT last_value FROM public.lost") > 1;
}
