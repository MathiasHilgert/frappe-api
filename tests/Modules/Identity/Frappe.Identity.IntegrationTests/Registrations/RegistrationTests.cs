using System.Net;
using System.Text.Json;

namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>From the form to the first session, on the real database, broker and mailbox.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class RegistrationTests(IdentityApp app)
{
    [Test]
    public async Task PersonWhoGivesTheCodeOfTheMail_HasAnAccountAndASession()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (X11; Linux x86_64) Firefox/146.0");

        var registration = await client.RegisteredAsync(email.ToUpperInvariant());
        await Assert.That(await SubjectsAsync(registration)).IsEqualTo(0);
        using var confirmed = await client.ConfirmAsync(registration, await app.CodeAsync(email));
        var session = await confirmed.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(session.GetProperty("token").GetString()!.Length).IsEqualTo(43);
        var idle = session.GetProperty("idleExpiresAt").GetDateTimeOffset();
        var absolute = session.GetProperty("absoluteExpiresAt").GetDateTimeOffset();
        await Assert.That(absolute - idle).IsEqualTo(TimeSpan.FromDays(23));
        await Assert.That(await SubjectsAsync(registration)).IsEqualTo(1);
        var accepted = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(kind || ' ' || version, ', ' ORDER BY kind) FROM identity.legal_acceptances WHERE subject_id = '{registration}'"
        );
        await Assert.That(accepted).IsEqualTo("privacy 0, terms 0");
    }

    [Test]
    public async Task NothingThatIdentifiesAPerson_NorOpensTheirAccount_IsReadableInTheDatabase()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);
        using var confirmed = await client.ConfirmAsync(registration, code);
        var token = (await confirmed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        List<string?> rows = [];
        foreach (
            var (table, key) in new[]
            {
                ("registrations", "id"),
                ("accounts", "id"),
                ("passwords", "id"),
                ("sessions", "subject_id"),
            }
        )
        {
            rows.Add(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT row_to_json(one)::text FROM identity.{table} AS one WHERE {key} = '{registration}'"
                )
            );
        }

        var stored = string.Join('\n', rows);
        foreach (var secret in new[] { email, "Martina", RegistrationSteps.Password, token })
            await Assert.That(stored).DoesNotContain(secret);

        await Assert.That(stored).Contains("$argon2id$");
    }

    [Test]
    public async Task UsedAddress_IsAnsweredTheSame_AndItsOwnerIsToldInTheirLanguage()
    {
        var email = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var owner = app.Http();
        owner.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-AR");
        var first = await owner.RegisteredAsync(email);
        using var confirmed = await owner.ConfirmAsync(first, await app.CodeAsync(email));
        confirmed.EnsureSuccessStatusCode();

        using var stranger = app.Http();
        using var answer = await stranger.RegisterAsync(email, "otra frase cualquiera");
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
        var mail = (await app.MailsAsync(email, count: 2))[0];
        using var again = await stranger.ConfirmAsync(body.GetProperty("registrationId").GetGuid(), "000000");

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert
            .That(body.EnumerateObject().Select(member => member.Name))
            .IsEquivalentTo(["registrationId", "codeExpiresAt", "nextCodeAt"]);
        await Assert.That(mail.Subject).IsEqualTo("Ya tenés una cuenta en Frappé");
        await Assert.That(mail.Text).Contains("Alguien quiso crear una cuenta con este email");
        await Assert.That(mail.Html).Contains($"{IdentityApp.Console}sign-in");
        await Assert.That(await again.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
    }

    [Test]
    public async Task PasswordThatCounts_IsTheOneOfTheRegistrationWhoseCodeWasGiven()
    {
        // Somebody else registers her address first, with a password they know.
        var email = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var client = app.Http();
        var theirs = await client.RegisteredAsync(email, "la frase de otra persona");
        var theirCode = await app.CodeAsync(email);
        var hers = await client.RegisteredAsync(email);
        var herCode = await app.CodeAsync(email, mails: 2);

        using var confirmed = await client.ConfirmAsync(hers, herCode);
        using var late = await client.ConfirmAsync(theirs, theirCode);

        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await late.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        await Assert.That(await SubjectsAsync(theirs)).IsEqualTo(0);
        await Assert
            .That(await HashAsync("passwords", "hash", hers))
            .IsEqualTo(await HashAsync("registrations", "password_hash", hers));
    }

    [Test]
    public async Task Code_IsUsedOnce()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.ConfirmAsync(registration, code)));

        var opened = answers.Count(answer => answer.StatusCode == HttpStatusCode.Created);
        var sessions = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.sessions WHERE subject_id = '{registration}'"
        );
        foreach (var answer in answers)
            answer.Dispose();

        await Assert.That(opened).IsEqualTo(1);
        await Assert.That(sessions).IsEqualTo(1);
    }

    [Test]
    public async Task CodeThatWasUsed_IsAnsweredAsAWrongOne()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);
        using var first = await client.ConfirmAsync(registration, code);

        using var again = await client.ConfirmAsync(registration, code);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await again.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
    }

    [Test]
    public async Task FiveWrongCodes_SpendIt_AndTheRightOneNoLongerWorks()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);

        for (var index = 0; index < 5; index++)
        {
            using var wrong = await client.ConfirmAsync(registration, RegistrationSteps.Wrong(code));
            await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        }

        using var right = await client.ConfirmAsync(registration, code);

        await Assert.That(await right.CodeOfProblemAsync()).IsEqualTo("identity.code.spent");
        await Assert.That(await SubjectsAsync(registration)).IsEqualTo(0);
    }

    [Test]
    public async Task ManyWrongCodesAtOnce_GetFiveTries_AndNobodyIsToldToTryAgain()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var wrong = RegistrationSteps.Wrong(await app.CodeAsync(email));

        var answers = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => client.ConfirmAsync(registration, wrong)));

        List<string> codes = [];
        foreach (var answer in answers)
        {
            codes.Add(await answer.CodeOfProblemAsync());
            answer.Dispose();
        }

        await Assert.That(codes.Count(code => code is "identity.code.rejected")).IsEqualTo(5);
        await Assert.That(codes.Count(code => code is "identity.code.spent")).IsEqualTo(25);
    }

    [Test]
    public async Task AskingAgain_SendsTheSameCode_AndANewOneOnceItExpired()
    {
        var email = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var first = await app.CodeAsync(email);

        await MoveBackAsync(registration, minutes: 14);
        using var again = await client.AskAgainAsync(registration);
        var second = await app.CodeAsync(email, mails: 2);
        await MoveBackAsync(registration, minutes: 15);
        using var expired = await client.ConfirmAsync(registration, first);
        using var third = await client.AskAgainAsync(registration);
        var replaced = await app.CodeAsync(email, mails: 3);
        using var old = await client.ConfirmAsync(registration, first);
        using var confirmed = await client.ConfirmAsync(registration, replaced);

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(second).IsEqualTo(first);
        await Assert.That(await expired.CodeOfProblemAsync()).IsEqualTo("identity.code.expired");
        await Assert.That(replaced).IsNotEqualTo(first);
        await Assert.That(await old.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task AskingWithinTheMinute_IsTold_HowLongToWait()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);

        using var again = await client.AskAgainAsync(registration);
        using var another = await client.RegisterAsync(email);

        foreach (var refused in new[] { again, another })
        {
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
            await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.too_soon");
            var wait = refused.Headers.RetryAfter!.Delta!.Value;
            await Assert.That(wait).IsBetween(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        }
    }

    [Test]
    public async Task LeakedPassword_IsRefused_AndDoesNotMakeThemWait()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();

        using var refused = await client.RegisterAsync(email, LeaksServer.Leaked);
        using var outdated = await client.RegisterAsync(email, terms: "1999");
        using var accepted = await client.RegisterAsync(email);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.password.leaked");
        await Assert.That(outdated.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await outdated.CodeOfProblemAsync()).IsEqualTo("identity.legal_document.outdated");
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
    }

    [Test]
    public async Task EveryFieldThatIsWrong_IsNamed()
    {
        using var client = app.Http();

        using var response = await client.PostAsJsonAsync(
            RegistrationSteps.At("v1/registrations"),
            new
            {
                givenName = " ",
                familyName = "http://evil",
                email = "ana",
                password = "corta",
                accepted = new { terms = " ", privacy = "0" },
            }
        );
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                problem.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("field").GetString()!)
            )
            .IsEquivalentTo(["givenName", "familyName", "email", "password", "accepted.terms"]);
    }

    [Test]
    public async Task FamilyName_IsNotNeeded_AndTheAcceptedVersionsAre()
    {
        using var client = app.Http();
        var (email, password) = (RegistrationSteps.NewAddress(), RegistrationSteps.Password);

        using var without = await client.PostAsJsonAsync(
            RegistrationSteps.At("v1/registrations"),
            new
            {
                givenName = "Ana",
                email,
                password,
                accepted = new { terms = "0", privacy = "0" },
            }
        );
        using var unaccepted = await client.PostAsJsonAsync(
            RegistrationSteps.At("v1/registrations"),
            new
            {
                givenName = "Ana",
                email,
                password,
            }
        );

        await Assert.That(without.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(unaccepted.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task RegistrationThatDoesNotExist_IsNotFound()
    {
        using var client = app.Http();

        using var asked = await client.AskAgainAsync(Guid.NewGuid());
        using var confirmed = await client.ConfirmAsync(Guid.NewGuid(), "000000");

        await Assert.That(asked.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments("es-AR", "Activá tu cuenta", "Hola Martina.")]
    [Arguments("es-MX", "Activa tu cuenta", "Hola, Martina.")]
    [Arguments("es-CO", "Activa tu cuenta", "Hola, Martina.")]
    [Arguments("en", "Activate your account", "Hi Martina.")]
    public async Task Mail_IsInTheLanguageTheyRegisteredIn_WithTheCodeAndTheButton(
        string language,
        string title,
        string greeting
    )
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var registration = await client.RegisteredAsync(email);
        var mail = (await app.MailsAsync(email))[0];
        var code = await app.CodeAsync(email);
        var page = $"{IdentityApp.Console}activate#code={code}";

        await Assert.That(mail.Text).StartsWith(title);
        await Assert.That(mail.Text).Contains(greeting);
        await Assert.That(mail.Text).Contains(page);

        // Whoever registered her address with their own password must not have her activate it with a button.
        await Assert.That(mail.Text + mail.Html).DoesNotContain(registration.ToString());
        await Assert.That(mail.Html).Contains(title);
        await Assert.That(WebUtility.HtmlDecode(mail.Html)).Contains($"href=\"{page}\"");
        await Assert.That(mail.Html.Split("class=\"digit\"").Length - 1).IsEqualTo(6);
        await Assert.That(mail.Html).Contains("prefers-color-scheme: dark");
        await Assert.That(mail.Images).IsEquivalentTo(["logo"]);
    }

    private Task<long> SubjectsAsync(Guid id) =>
        app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM identity.subjects WHERE id = '{id}'")!;

    private Task<string?> HashAsync(string table, string column, Guid id) =>
        app.ScalarAsOwnerAsync<string>($"SELECT {column} FROM identity.{table} WHERE id = '{id}'");

    /// <summary>As if the last mail had been sent that much before.</summary>
    private Task MoveBackAsync(Guid registration, int minutes) =>
        app.ExecuteAsOwnerAsync(
            $"UPDATE identity.registrations SET code_sent_at = code_sent_at - interval '{minutes} minutes' WHERE id = '{registration}'"
        );
}
