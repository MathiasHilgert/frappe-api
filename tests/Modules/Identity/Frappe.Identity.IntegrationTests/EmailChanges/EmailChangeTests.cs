using System.Net;
using System.Text.Json;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.EmailChanges;

/// <summary>Somebody who is signed in wants another address.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class EmailChangeTests(IdentityApp app)
{
    [Test]
    public async Task NewAddress_CountsOnlyAfterItsCode()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();

        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        using var before = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        using var early = await client.SignInAsync(email, RegistrationSteps.Password);
        using var confirmed = await person.Client.ConfirmEmailAsync(change, code);
        using var old = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        using var after = await client.SignInAsync(email, RegistrationSteps.Password);

        await Assert.That(before.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(old.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    [Arguments(
        "es-AR",
        "Confirmá tu email nuevo",
        "Cambió el email de tu cuenta",
        "Escribinos ya a support@frappe.la."
    )]
    [Arguments(
        "es-MX",
        "Confirma tu correo nuevo",
        "Cambió el correo de tu cuenta",
        "Escríbenos ya a support@frappe.la."
    )]
    [Arguments(
        "en",
        "Confirm your new email",
        "The email of your account changed",
        "Write to us now at support@frappe.la."
    )]
    public async Task NewAddressGetsTheCode_AndTheOldOneIsTold(
        string language,
        string title,
        string notice,
        string support
    )
    {
        var person = await app.SignedUpAsync(language: language);
        var email = RegistrationSteps.NewAddress();

        var change = await person.Client.AskedForAsync(email);
        var mail = (await app.MailsAsync(email))[0];
        var code = await app.CodeAsync(email);
        using var confirmed = await person.Client.ConfirmEmailAsync(change, code);
        var told = (await app.MailsAsync(person.Email, count: 2))[0];

        await Assert.That(mail.Text).StartsWith(title);
        await Assert.That(mail.Text).Contains($"{IdentityApp.Console}confirm-email#change={change}&code={code}");
        await Assert.That(mail.Images).IsEquivalentTo(["logo"]);
        await Assert.That(told.Text).StartsWith(notice);
        await Assert.That(told.Text).Contains(support);
        await Assert.That(told.Text).DoesNotContain(email);
        await Assert.That(told.Html).DoesNotContain("<a ");
    }

    [Test]
    [Arguments("es-AR", "Ya tenés una cuenta en Frappé", "Alguien quiso pasar otra cuenta a este email")]
    [Arguments("es-MX", "Ya tienes una cuenta en Frappé", "Alguien quiso pasar otra cuenta a este correo")]
    [Arguments("en", "You already have a Frappé account", "Someone tried to move another account to this email")]
    public async Task AddressOfAnotherAccount_IsAnsweredTheSame_AndItsOwnerIsToldInTheirLanguage(
        string language,
        string subject,
        string what
    )
    {
        var person = await app.SignedUpAsync();
        var other = await app.SignedUpAsync(PatientAllowance.Prefix, language);

        using var asked = await person.Client.AskForAsync(other.Email);
        using var free = await person.Client.AskForAsync(RegistrationSteps.NewAddress());
        var mail = (await app.MailsAsync(other.Email, count: 2))[0];

        await Assert.That(asked.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await MembersAsync(asked)).IsEquivalentTo(await MembersAsync(free));
        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(what);
        await Assert.That(mail.Text).DoesNotContain(person.Email);
        await Assert.That(mail.Html).Contains($"{IdentityApp.Console}sign-in");
    }

    [Test]
    public async Task AddressOfAnotherAccount_TakesNoCode_AndAskingAgainIsAnsweredTheSame()
    {
        var person = await app.SignedUpAsync();
        var other = await app.SignedUpAsync(PatientAllowance.Prefix);
        var change = await person.Client.AskedForAsync(other.Email);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.email_changes SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{change}'"
        );
        var right = app.Services.GetRequiredService<ICodes>().Of(new EmailChangeId(change), 1);

        using var again = await person.Client.PostAsync(
            RegistrationSteps.At($"v1/me/email-changes/{change}/codes"),
            content: null
        );
        using var refused = await person.Client.ConfirmEmailAsync(change, right.Value);

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await MembersAsync(again)).IsEquivalentTo(["emailChangeId", "codeExpiresAt", "nextCodeAt"]);
        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
    }

    [Test]
    public async Task AddressSomebodyTookMeanwhile_IsAnsweredAsAWrongCode()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        using var registered = await client.ConfirmAsync(registration, await app.CodeAsync(email, mails: 2));

        using var refused = await person.Client.ConfirmEmailAsync(change, code);

        await Assert.That(registered.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
    }

    [Test]
    public async Task ChangeOfSomebodyElse_IsNotFound_EvenWithItsCode()
    {
        // Eve asks for the address of Ana, who reads the code in her mail and is signed in as herself.
        var (eve, ana) = (await app.SignedUpAsync(), await app.SignedUpAsync());
        var email = RegistrationSteps.NewAddress();
        var change = await eve.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);

        using var refused = await ana.Client.ConfirmEmailAsync(change, code);
        using var again = await ana.Client.PostAsync(
            RegistrationSteps.At($"v1/me/email-changes/{change}/codes"),
            content: null
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task FiveWrongCodes_SpendIt_AndTheSameAddressIsNoChange()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        for (var index = 0; index < 5; index++)
        {
            using var wrong = await person.Client.ConfirmEmailAsync(change, RegistrationSteps.Wrong(code));
            await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        }

        using var spent = await person.Client.ConfirmEmailAsync(change, code);
        using var same = await person.Client.AskForAsync(person.Email.ToUpperInvariant());

        await Assert.That(await spent.CodeOfProblemAsync()).IsEqualTo("identity.code.spent");
        await Assert.That(await same.CodeOfProblemAsync()).IsEqualTo("identity.email_change.same_address");
    }

    [Test]
    public async Task SessionLeftOpen_ChangesNoAddress_AndAskingAgainSendsTheSameCode()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE identity.email_changes SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{change}';
            UPDATE identity.subjects SET sessions_valid_from = sessions_valid_from - interval '10 minutes' WHERE id = '{person.Id}';
            UPDATE identity.sessions SET proven_at = proven_at - interval '10 minutes' WHERE subject_id = '{person.Id}';
            """
        );

        using var refused = await person.Client.AskForAsync(RegistrationSteps.NewAddress());
        using var again = await person.Client.PostAsync(
            RegistrationSteps.At($"v1/me/email-changes/{change}/codes"),
            content: null
        );

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("platform.request.reauthentication_required");
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await app.CodeAsync(email, mails: 2)).IsEqualTo(code);
    }

    [Test]
    public async Task ChangeAskedForBeforeThePasswordChanged_NoLongerWorks()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        using var changed = await person.Client.ChangePasswordAsync();

        using var refused = await person.Client.ConfirmEmailAsync(change, code);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.email_changes SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{change}'"
        );
        using var again = await person.Client.PostAsync(
            RegistrationSteps.At($"v1/me/email-changes/{change}/codes"),
            content: null
        );
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await app.Mailbox.ReadAsync(email)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task ChangeAskedForAfterAReplicaAheadEndedTheSessions_Works()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE identity.subjects SET sessions_valid_from = now() + interval '1 minute' WHERE id = '{person.Id}';
            UPDATE identity.sessions SET proven_at = now() + interval '2 minutes' WHERE subject_id = '{person.Id}';
            """
        );

        await app.MovedAsync(person, email);

        using var client = app.Http();
        using var after = await client.SignInAsync(email, RegistrationSteps.Password);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task ChangeAskedForBeforeTheAccountWasRecovered_NoLongerWorks()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        using var recovered = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 2));
        using var owner = app.With(await recovered.TokenAsync());

        using var refused = await owner.ConfirmEmailAsync(change, code);

        await Assert.That(await owner.IsSignedInAsync()).IsTrue();
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task RightCodeGivenTwiceAtOnce_MovesTheAccount_AndBothAreToldSo()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var other = await person.Client.AskedForAsync(RegistrationSteps.NewAddress());
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);

        // The other change is forgotten after this one is read, and before it is written.
        await app.SlowDownAsync("email_changes", "DELETE", other);
        var answers = await Task.WhenAll(person.Client.ConfirmEmailAsync(change, code), AgainMeanwhileAsync());

        foreach (var answer in answers)
        {
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
            answer.Dispose();
        }

        async Task<HttpResponseMessage> AgainMeanwhileAsync()
        {
            await app.SlowWriteBeganAsync();
            return await person.Client.ConfirmEmailAsync(change, code);
        }
    }

    [Test]
    public async Task ManyWrongCodesAtOnce_GetFiveTries_AndNobodyIsToldToTryAgain()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var wrong = RegistrationSteps.Wrong(await app.CodeAsync(email));

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 12).Select(_ => person.Client.ConfirmEmailAsync(change, wrong))
        );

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
    public async Task OtherChangesAskedFor_StopCounting_OnceOneIsConfirmed()
    {
        var person = await app.SignedUpAsync();
        var (first, second) = (RegistrationSteps.NewAddress(), RegistrationSteps.NewAddress());
        var older = await person.Client.AskedForAsync(first);
        var olderCode = await app.CodeAsync(first);
        await app.MovedAsync(person, second);

        using var refused = await person.Client.ConfirmEmailAsync(older, olderCode);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ResetOfThePreviousAddress_NoLongerWorks()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 2);
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        using var refused = await client.ResetAsync(reset, code);

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
    }

    [Test]
    public async Task RegistrationThatWasUsed_SendsNoCode_OnceItsOwnerHasAnotherAddress()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        var used = await app.CodeAsync(person.Email);
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.registrations SET code_sent_at = code_sent_at - interval '2 minutes' WHERE id = '{person.Id}'"
        );
        using var client = app.Http();

        using var again = await client.AskAgainAsync(person.Id);
        var other = app
            .Services.GetRequiredService<ICodes>()
            .Of(new RegistrationId(await client.RegisteredAsync(person.Email)), 1);

        // The mail of the second registration is there, so the one asked for before was not going to arrive.
        await FrappeApp.WaitUntilAsync(async () => await MailsWithAsync(other.Value) == 1, "the other code arrives");
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await MailsWithAsync(used)).IsEqualTo(1);

        async Task<int> MailsWithAsync(string code) =>
            (await app.Mailbox.ReadAsync(person.Email)).Count(mail =>
                mail.Subject.Contains(code, StringComparison.Ordinal)
            );
    }

    private static async Task<IEnumerable<string>> MembersAsync(HttpResponseMessage answer) =>
        (await answer.Content.ReadFromJsonAsync<JsonElement>()).EnumerateObject().Select(member => member.Name);
}
