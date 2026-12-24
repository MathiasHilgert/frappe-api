using System.Net;
using System.Text.Json;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure.Persistence;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.Passwords;

/// <summary>Somebody forgot their password and chooses another with the code of a mail.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class PasswordResetTests(IdentityApp app)
{
    [Test]
    public async Task PersonWhoGivesTheCode_HasAnotherPassword_AndOnlyTheNewSession()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();

        var reset = await client.ForgottenAsync(person.Email);
        using var confirmed = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 2));
        using var session = app.With(await confirmed.TokenAsync());
        using var old = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        using var current = await client.SignInAsync(person.Email, PasswordSteps.Another);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await session.IsSignedInAsync()).IsTrue();
        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
        await Assert.That((await session.SessionsAsync()).Count).IsEqualTo(2);
        await Assert.That(old.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(current.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task AddressWithNoAccount_IsAnsweredTheSame_AndGetsNoMail()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        var nobody = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var client = app.Http();

        using var unknown = await client.ForgetAsync(nobody);
        using var known = await client.ForgetAsync(person.Email);
        var body = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        using var guessed = await client.ResetAsync(body.GetProperty("passwordResetId").GetGuid(), "000000");

        // The mail of the second one is there, so the first one, which was asked for before, was not going to arrive.
        await app.MailsAsync(person.Email, count: 2);
        await Assert.That(unknown.StatusCode).IsEqualTo(known.StatusCode);
        await Assert
            .That(body.EnumerateObject().Select(member => member.Name))
            .IsEquivalentTo(["passwordResetId", "codeExpiresAt", "nextCodeAt"]);
        await Assert.That(await guessed.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        await Assert.That(await app.Mailbox.ReadAsync(nobody)).IsEmpty();
    }

    [Test]
    public async Task WhoseResetItIs_IsFoundWithoutReadingEveryAccount()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var known = await client.ForgottenAsync(person.Email);
        var ofNobody = await client.ForgottenAsync(RegistrationSteps.NewAddress(PatientAllowance.Prefix));
        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var resets = scope.ServiceProvider.GetRequiredService<IPasswordResetRepository>();

        // A few accounts are read whole whatever is asked. These are gone with the transaction.
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context
            .Database.SqlQueryRaw<Guid>(
                """
                WITH many AS MATERIALIZED (SELECT gen_random_uuid() AS id FROM generate_series(1, 5000)),
                made AS (
                  INSERT INTO identity.subjects
                  SELECT (jsonb_populate_record(one, jsonb_build_object('id', many.id))).*
                  FROM identity.subjects AS one, many WHERE one.id = {0}
                )
                INSERT INTO identity.accounts (id, locale, email_lookup)
                SELECT id, 'es-AR', uuid_send(id) FROM many RETURNING id
                """,
                person.Id
            )
            .ToListAsync();

        var before = await ReadAsync();
        var found = await resets.FindTargetAsync(new(known), CancellationToken.None);
        var nobody = await resets.FindTargetAsync(new(ofNobody), CancellationToken.None);
        var none = await resets.FindTargetAsync(PasswordResetId.New(), CancellationToken.None);
        var subjects = scope.ServiceProvider.GetRequiredService<ISubjectRepository>();
        var password = await subjects.FindPasswordAsync(Email.Create(person.Email).Value, CancellationToken.None);
        var noPassword = await subjects.FindPasswordAsync(
            Email.Create(RegistrationSteps.NewAddress()).Value,
            CancellationToken.None
        );
        var read = await ReadAsync() - before;

        await Assert.That(found!.SubjectId!.Value.Value).IsEqualTo(person.Id);
        await Assert.That(nobody!.SubjectId).IsNull();
        await Assert.That(none).IsNull();
        await Assert.That(password!.SubjectId.Value).IsEqualTo(person.Id);
        await Assert.That(noPassword).IsNull();
        // The time of an address that has no account would tell that it is not there.
        await Assert.That(read).IsLessThan(1000);

        Task<long> ReadAsync() =>
            context
                .Database.SqlQueryRaw<long>(
                    """
                    SELECT sum(coalesce(seq_tup_read, 0) + coalesce(idx_tup_fetch, 0))::bigint AS "Value"
                    FROM pg_stat_xact_user_tables WHERE relname IN ('subjects', 'accounts', 'passwords')
                    """
                )
                .SingleAsync();
    }

    [Test]
    public async Task Reset_IsUsedOnce_AndTheOlderOnesWithIt()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var older = await client.ForgottenAsync(person.Email);
        var olderCode = await app.CodeAsync(person.Email, mails: 2);
        var other = await client.ForgottenAsync(person.Email);
        var otherCode = await app.CodeAsync(person.Email, mails: 3);

        using var first = await client.ResetAsync(other, otherCode);
        using var again = await client.ResetAsync(other, otherCode, "una tercera frase");
        using var late = await client.ResetAsync(older, olderCode, "una cuarta frase");
        using var signedIn = await client.SignInAsync(person.Email, PasswordSteps.Another);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await again.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        await Assert.That(await late.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        await Assert.That(signedIn.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task TwoResetsOfAnAddress_GivenAtOnce_ChangeThePasswordOnce()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var first = await client.ForgottenAsync(person.Email);
        var firstCode = await app.CodeAsync(person.Email, mails: 2);
        var second = await client.ForgottenAsync(person.Email);
        var secondCode = await app.CodeAsync(person.Email, mails: 3);

        var answers = await Task.WhenAll(
            client.ResetAsync(first, firstCode),
            client.ResetAsync(second, secondCode, "una tercera frase")
        );

        await Assert.That(answers.Count(answer => answer.StatusCode is HttpStatusCode.Created)).IsEqualTo(1);
        var refused = answers.Single(answer => answer.StatusCode is not HttpStatusCode.Created);
        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        foreach (var answer in answers)
            answer.Dispose();
    }

    [Test]
    public async Task RightCode_ChangesThePassword_ThoughSomebodyTriesAnotherMeanwhile()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var other = await client.ForgottenAsync(person.Email);
        await app.MailsAsync(person.Email, count: 2);
        var reset = await client.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 3);

        // The other reset is closed after this one is read, and before it is written.
        await app.SlowDownAsync("password_resets", "UPDATE", other);
        var answers = await Task.WhenAll(client.ResetAsync(reset, code), WrongMeanwhileAsync());

        using var confirmed = answers[0];
        using var wrong = answers[1];
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");

        async Task<HttpResponseMessage> WrongMeanwhileAsync()
        {
            await app.SlowWriteBeganAsync();
            return await client.ResetAsync(reset, RegistrationSteps.Wrong(code));
        }
    }

    [Test]
    public async Task ManyWrongCodesAtOnce_GetFiveTries_AndNobodyIsToldToTryAgain()
    {
        using var client = app.Http();
        var reset = await client.ForgottenAsync(RegistrationSteps.NewAddress(PatientAllowance.Prefix));

        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => client.ResetAsync(reset, "000000")));

        List<string> codes = [];
        foreach (var answer in answers)
        {
            codes.Add(await answer.CodeOfProblemAsync());
            answer.Dispose();
        }

        await Assert.That(codes.Count(code => code is "identity.code.rejected")).IsEqualTo(5);
        await Assert.That(codes.Count(code => code is "identity.code.spent")).IsEqualTo(7);
    }

    [Test]
    public async Task FiveWrongCodes_SpendIt_AndALeakedPasswordSpendsNone()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 2);

        for (var index = 0; index < 6; index++)
        {
            using var leaked = await client.ResetAsync(reset, code, LeaksServer.Leaked);
            await Assert.That(await leaked.CodeOfProblemAsync()).IsEqualTo("identity.password.leaked");
        }

        for (var index = 0; index < 5; index++)
        {
            using var wrong = await client.ResetAsync(reset, RegistrationSteps.Wrong(code));
            await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        }

        using var spent = await client.ResetAsync(reset, code);

        await Assert.That(await spent.CodeOfProblemAsync()).IsEqualTo("identity.code.spent");
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task AskingAgain_SendsTheSameCode_AndWithinTheMinuteItWaits()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        var first = await app.CodeAsync(person.Email, mails: 2);

        using var early = await AgainAsync(client, reset);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.password_resets SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{reset}'"
        );
        using var again = await AgainAsync(client, reset);
        using var unknown = await AgainAsync(client, Guid.NewGuid());

        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await app.CodeAsync(person.Email, mails: 3)).IsEqualTo(first);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments("es-AR", "Cambiá tu contraseña")]
    [Arguments("es-MX", "Cambia tu contraseña")]
    [Arguments("en", "Change your password")]
    public async Task Mail_IsInTheLanguageOfTheAccount_AndItsButtonWorksOnAnyDevice(string language, string title)
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix, language);
        using var client = app.Http();

        var reset = await client.ForgottenAsync(person.Email);
        var mail = (await app.MailsAsync(person.Email, count: 2))[0];
        var code = await app.CodeAsync(person.Email, mails: 2);

        await Assert.That(mail.Text).StartsWith(title);
        await Assert.That(mail.Text).Contains($"{IdentityApp.Console}choose-password#reset={reset}&code={code}");
        await Assert.That(mail.Html).Contains(title);
        await Assert.That(mail.Images).IsEquivalentTo(["logo"]);
    }

    private static Task<HttpResponseMessage> AgainAsync(HttpClient client, Guid reset) =>
        client.PostAsync(RegistrationSteps.At($"v1/password-resets/{reset}/codes"), content: null);
}
