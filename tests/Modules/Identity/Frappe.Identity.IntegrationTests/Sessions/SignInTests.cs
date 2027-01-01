using System.Net;
using System.Text.Json;
using Frappe.Identity.IntegrationTests.Registrations;
using Npgsql;

namespace Frappe.Identity.IntegrationTests.Sessions;

[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class SignInTests(IdentityApp app)
{
    [Test]
    public async Task PersonWithTheirPassword_IsIn_HoweverTheyWriteTheirAddress()
    {
        var person = await app.SignedUpAsync();
        using var client = app.Http();

        using var opened = await client.SignInAsync(person.Email.ToUpperInvariant(), RegistrationSteps.Password);
        using var session = app.With(await opened.TokenAsync());

        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await session.IsSignedInAsync()).IsTrue();
        await Assert.That((await session.SessionsAsync()).Count).IsEqualTo(2);
    }

    [Test]
    public async Task DomainWithAccents_IsOneAccount_WhicheverWayItIsWritten()
    {
        var name = $"{PatientAllowance.Prefix}{Guid.NewGuid():N}";
        using var client = app.Http();
        var registration = await client.RegisteredAsync($"{name}@xn--pea-8ma.example");
        using var confirmed = await client.ConfirmAsync(
            registration,
            await app.CodeAsync($"{name}@xn--pea-8ma.example")
        );

        using var opened = await client.SignInAsync($"{name}@peña.example", RegistrationSteps.Password);
        using var session = app.With(await opened.TokenAsync());
        var profile = await session.GetFromJsonAsync<JsonElement>(RegistrationSteps.At("v1/me"));
        await client.RegisteredAsync($"{name}@peña.example");
        var mail = (await app.MailsAsync($"{name}@xn--pea-8ma.example", count: 2))[0];

        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(profile.GetProperty("email").GetString()).IsEqualTo($"{name}@peña.example");
        await Assert.That(mail.Subject).IsEqualTo("You already have a Frappé account");
    }

    [Test]
    public async Task WrongPassword_AndAddressWithNoAccount_AreAnsweredTheSame()
    {
        var person = await app.SignedUpAsync();
        using var client = app.Http();

        using var wrong = await client.SignInAsync(person.Email, "otra frase cualquiera");
        using var unknown = await client.SignInAsync(RegistrationSteps.NewAddress(), RegistrationSteps.Password);

        await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        var said = await SaidAsync(wrong);
        await Assert.That(said).StartsWith("identity.sign_in.rejected: ");
        await Assert.That(await SaidAsync(unknown)).IsEqualTo(said);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task AfterTenFailures_ThatPlaceWaits_EvenWithTheRightPassword(bool hasAccount)
    {
        var email = hasAccount ? (await app.SignedUpAsync()).Email : RegistrationSteps.NewAddress();
        using var client = app.Http();
        for (var index = 0; index < 10; index++)
        {
            using var wrong = await client.SignInAsync(email, "otra frase cualquiera");
            await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        }

        using var limited = await client.SignInAsync(email, RegistrationSteps.Password);

        await Assert.That(limited.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(await limited.CodeOfProblemAsync()).IsEqualTo("identity.sign_in.too_many_failures");
        await Assert.That(limited.Headers.RetryAfter!.Delta!.Value).IsLessThanOrEqualTo(TimeSpan.FromMinutes(16));
    }

    [Test]
    public async Task GettingItRight_ForgetsTheFailures()
    {
        var person = await app.SignedUpAsync();
        using var client = app.Http();

        for (var round = 0; round < 2; round++)
        {
            for (var index = 0; index < 9; index++)
            {
                using var wrong = await client.SignInAsync(person.Email, "otra frase cualquiera");
                await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
            }

            using var right = await client.SignInAsync(person.Email, RegistrationSteps.Password);
            await Assert.That(right.StatusCode).IsEqualTo(HttpStatusCode.Created);
        }
    }

    [Test]
    public async Task PasswordThatChangesWhileItIsChecked_OpensNothing()
    {
        var person = await app.SignedUpAsync();
        var hash = await app.ScalarAsOwnerAsync<string>(
            $"SELECT hash FROM identity.passwords WHERE id = '{person.Id}'"
        );
        app.WhileChecking[hash!] = () =>
            app.ExecuteAsOwnerAsync(
                $"UPDATE identity.passwords SET hash = 'another', changed_at = now() WHERE id = '{person.Id}'"
            );
        using var client = app.Http();

        using var refused = await client.SignInAsync(person.Email, RegistrationSteps.Password);

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.sign_in.rejected");
        await Assert.That((await person.Client.SessionsAsync()).Count).IsEqualTo(1);
    }

    [Test]
    public async Task ChangeThatIsAboutToCommit_IsWaitedFor()
    {
        var person = await app.SignedUpAsync();
        var hash = await app.ScalarAsOwnerAsync<string>(
            $"SELECT hash FROM identity.passwords WHERE id = '{person.Id}'"
        );
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task changing = Task.CompletedTask;
        app.WhileChecking[hash!] = () =>
        {
            changing = ChangeSlowlyAsync(person.Id, held);
            return held.Task;
        };
        using var client = app.Http();

        using var refused = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        await changing;

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.sign_in.rejected");
    }

    [Test]
    public async Task EmptyPassword_IsNotEvenTried()
    {
        using var client = app.Http();

        using var response = await client.SignInAsync("ana", string.Empty);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                problem.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("field").GetString()!)
            )
            .IsEquivalentTo(["email", "password"]);
    }

    private static async Task<string> SaidAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return $"{problem.GetProperty("code")}: {problem.GetProperty("title")}. {problem.GetProperty("detail")}";
    }

    /// <summary>Holds the person, changes their password and takes its time to commit.</summary>
    private async Task ChangeSlowlyAsync(Guid subject, TaskCompletionSource held)
    {
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var hold = new NpgsqlCommand(
            "SELECT 1 FROM identity.subjects WHERE id = $1 FOR UPDATE",
            connection,
            transaction
        );
        hold.Parameters.Add(new() { Value = subject });
        await hold.ExecuteNonQueryAsync();
        held.SetResult();
        await using var change = new NpgsqlCommand(
            "UPDATE identity.passwords SET changed_at = now() WHERE id = $1 AND pg_sleep(0.5) IS NOT NULL",
            connection,
            transaction
        );
        change.Parameters.Add(new() { Value = subject });
        await change.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }
}
