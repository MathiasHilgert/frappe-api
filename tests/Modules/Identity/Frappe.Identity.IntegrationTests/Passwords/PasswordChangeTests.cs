using System.Diagnostics.CodeAnalysis;
using System.Net;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Identity.IntegrationTests.Passwords;

/// <summary>Somebody who is signed in chooses another password.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class PasswordChangeTests(IdentityApp app)
{
    private const string Laptop = "Mozilla/5.0 (Windows NT 10.0) Chrome/143.0.0.0 Safari/537.36";

    [Test]
    public async Task SessionLeftOpen_IsNotEnough_UntilTheyProveItIsThem()
    {
        var person = await app.SignedUpAsync();
        await ForgetTheProofAsync(person.Id);

        using var refused = await person.Client.ChangePasswordAsync();
        using var wrong = await person.Client.ProveAsync("otra frase cualquiera");
        using var still = await person.Client.ChangePasswordAsync();
        using var proven = await person.Client.ProveAsync();
        using var changed = await person.Client.ChangePasswordAsync();

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("platform.request.reauthentication_required");
        await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.sign_in.rejected");
        await Assert.That(still.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(proven.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Change_ClosesEveryOtherSession_AndTheOneThatAsksGoesOn()
    {
        var person = await app.SignedUpAsync();
        using var laptop = await app.SignedInAsync(person, Laptop);

        using var changed = await laptop.ChangePasswordAsync();
        using var client = app.Http();
        using var old = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        using var current = await client.SignInAsync(person.Email, PasswordSteps.Another);

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await laptop.IsSignedInAsync()).IsTrue();
        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
        await Assert.That(old.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(current.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    [Arguments("es-AR", "Cambió tu contraseña", "¿No fuiste vos?")]
    [Arguments("es-MX", "Cambió tu contraseña", "¿No fuiste tú?")]
    [Arguments("en", "Your password changed", "Was it not you?")]
    public async Task Change_IsToldToItsOwner_WithAWayBack(string language, string title, string question)
    {
        var person = await app.SignedUpAsync(language: language);

        using var changed = await person.Client.ChangePasswordAsync();
        var mail = (await app.MailsAsync(person.Email, count: 2))[0];

        await Assert.That(mail.Text).StartsWith(title);
        await Assert.That(mail.Text).Contains(question);
        await Assert.That(mail.Html).Contains($"{IdentityApp.Console}forgot-password");
        await Assert.That(mail.Images).IsEquivalentTo(["logo"]);
    }

    [Test]
    public async Task LeakedPassword_IsRefused_AndTheOneTheyHadStays()
    {
        var person = await app.SignedUpAsync();

        using var refused = await person.Client.ChangePasswordAsync(LeaksServer.Leaked);
        using var client = app.Http();
        using var signedIn = await client.SignInAsync(person.Email, RegistrationSteps.Password);

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.password.leaked");
        await Assert.That(signedIn.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task ProvingAndSigningIn_ShareTheirFailures()
    {
        var person = await app.SignedUpAsync();
        using var client = app.Http();
        for (var index = 0; index < 5; index++)
        {
            using var wrong = await person.Client.ProveAsync("otra frase cualquiera");
            using var other = await client.SignInAsync(person.Email, "otra frase cualquiera");
            await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
            await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        }

        using var limited = await person.Client.ProveAsync();

        await Assert.That(limited.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(await limited.CodeOfProblemAsync()).IsEqualTo("identity.sign_in.too_many_failures");
    }

    [Test]
    public async Task SignInWithTheOldPassword_ThatIsOnItsWay_OpensNothingThatLasts()
    {
        var person = await app.SignedUpAsync();
        var hash = await app.ScalarAsOwnerAsync<string>(
            $"SELECT hash FROM identity.passwords WHERE id = '{person.Id}'"
        );
        app.WhileChecking[hash!] = async () =>
        {
            using var changed = await person.Client.ChangePasswordAsync();
            changed.EnsureSuccessStatusCode();
        };
        using var client = app.Http();

        using var refused = await client.SignInAsync(person.Email, RegistrationSteps.Password);

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.sign_in.rejected");
        await Assert.That((await person.Client.SessionsAsync()).Count).IsEqualTo(1);
    }

    [Test]
    public async Task SessionThatEndsDuringTheChange_DoesNotComeBack_NorTakesTheAccount()
    {
        // Somebody else holds a session of hers and changes the password. She recovers the account while they do.
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var hers = app.Http();
        var reset = await hers.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 2);
        var theirs = $"la frase de otra persona {Guid.NewGuid():N}";
        app.WhileChecking[theirs] = async () =>
        {
            using var recovered = await hers.ResetAsync(reset, code);
            recovered.EnsureSuccessStatusCode();
        };

        using var changed = await person.Client.ChangePasswordAsync(theirs);
        using var signedIn = await hers.SignInAsync(person.Email, PasswordSteps.Another);

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
        await Assert.That(signedIn.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task SessionBeingOpened_IsOlderThanTheChangeThatWaitsForIt(bool isReset)
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var laptop = await app.SignedInAsync(person, Laptop);
        using var client = app.Http();
        var reset = isReset ? await client.ForgottenAsync(person.Email) : Guid.Empty;
        var code = isReset ? await app.CodeAsync(person.Email, mails: 2) : string.Empty;

        // As a sign-in does: it holds the person, and its session is proven while it does.
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await RunAsync(transaction, $"SELECT 1 FROM identity.subjects WHERE id = '{person.Id}' FOR UPDATE");
#pragma warning disable CA2025 // It is awaited below, before the client is disposed.
        var changing = isReset ? client.ResetAsync(reset, code) : person.Client.ChangePasswordAsync();
#pragma warning restore CA2025
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM pg_stat_activity WHERE {connection.ProcessID} = ANY(pg_blocking_pids(pid))"
                ) > 0,
            "the change waits for the person"
        );
        await RunAsync(
            transaction,
            $"UPDATE identity.sessions SET proven_at = clock_timestamp() WHERE subject_id = '{person.Id}' AND device IS NOT NULL"
        );
        await transaction.CommitAsync();
        using var changed = await changing;

        await Assert.That(changed.IsSuccessStatusCode).IsTrue();
        await Assert.That(await laptop.IsSignedInAsync()).IsFalse();
    }

    [Test]
    public async Task ResetSheAskedFor_SurvivesAChangeMadeFromASession()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var hers = app.Http();
        var reset = await hers.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 2);

        using var changed = await person.Client.ChangePasswordAsync("la frase de otra persona");
        using var recovered = await hers.ResetAsync(reset, code);

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(recovered.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
    }

    [Test]
    public async Task ManySignInsAndAChangeAtOnce_LeaveNoSessionOfTheOldPassword()
    {
        var person = await app.SignedUpAsync();
        var clients = Enumerable.Range(0, 6).Select(_ => app.Http()).ToArray();

        var signIns = clients.Select(client => client.SignInAsync(person.Email, RegistrationSteps.Password)).ToArray();
        using var changed = await person.Client.ChangePasswordAsync();
        var opened = await Task.WhenAll(signIns);
        var alive = 0;
        foreach (var answer in opened.Where(answer => answer.IsSuccessStatusCode))
        {
            using var session = app.With(await answer.TokenAsync());
            alive += await session.IsSignedInAsync() ? 1 : 0;
        }

        foreach (var one in opened)
            one.Dispose();

        foreach (var client in clients)
            client.Dispose();

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(alive).IsEqualTo(0);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task NobodySignedIn_ChangesNothing()
    {
        using var client = app.Http();

        using var changed = await client.ChangePasswordAsync();
        using var proven = await client.ProveAsync();

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(proven.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The SQL is written by the test itself."
    )]
    private static async Task RunAsync(NpgsqlTransaction transaction, string sql)
    {
        await using var command = new NpgsqlCommand(sql, transaction.Connection, transaction);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>As if they had signed in ten minutes ago.</summary>
    private Task ForgetTheProofAsync(Guid subject) =>
        app.ExecuteAsOwnerAsync(
            $"""
            UPDATE identity.subjects SET sessions_valid_from = sessions_valid_from - interval '10 minutes' WHERE id = '{subject}';
            UPDATE identity.sessions SET proven_at = proven_at - interval '10 minutes' WHERE subject_id = '{subject}';
            """
        );
}
