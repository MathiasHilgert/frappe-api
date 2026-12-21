using System.Net;

namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>
/// The connection to the database is lost once, on the write that matters, and the platform runs the request again.
/// Nobody is told to wait, or that their code is spent, for something they did once.
/// </summary>
[ClassDataSource<LostConnectionApp>(Shared = SharedType.PerClass)]
[NotInParallel]
public sealed class LostConnectionTests(LostConnectionApp app)
{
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
