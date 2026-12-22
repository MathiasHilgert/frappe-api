using System.Net;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Recoveries.GiveAccountBack;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Identity.IntegrationTests.Codes;

/// <summary>Somebody who guesses codes of an address, one request after another.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class CodeFailureTests(IdentityApp app)
{
    [Test]
    public async Task TwentyWrongCodesInARow_StopEveryCodeOfTheAddress_AndNotItsPassword()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        await GuessAsync(client, person.Email, resets: 4);
        var reset = await client.ForgottenAsync(person.Email);
        var right = await app.CodeAsync(person.Email, mails: 6);

        using var refused = await client.ResetAsync(reset, right);
        using var registered = await client.ConfirmAsync(await client.RegisteredAsync(person.Email), "000000");
        using var signedIn = await client.SignInAsync(person.Email, RegistrationSteps.Password);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.too_many_failures");
        await Assert.That(refused.Headers.RetryAfter!.Delta!.Value).IsGreaterThan(TimeSpan.FromHours(1));
        await Assert.That(await registered.CodeOfProblemAsync()).IsEqualTo("identity.code.too_many_failures");
        await Assert.That(signedIn.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task AddressWithNoAccount_IsStoppedTheSame()
    {
        var nobody = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var client = app.Http();
        await GuessAsync(client, nobody, resets: 4);

        using var refused = await client.ResetAsync(await client.ForgottenAsync(nobody), "000000");

        await Assert.That(await refused.CodeOfProblemAsync()).IsEqualTo("identity.code.too_many_failures");
    }

    [Test]
    public async Task RightCode_ForgetsTheWrongOnes_WhateverItIsFor()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();

        await GuessAsync(client, person.Email, resets: 3);
        var first = await client.ForgottenAsync(person.Email);
        using var recovered = await client.ResetAsync(first, await app.CodeAsync(person.Email, mails: 5));
        await GuessAsync(client, person.Email, resets: 3);
        var second = await client.ForgottenAsync(person.Email);
        using var again = await client.ResetAsync(
            second,
            await app.CodeAsync(person.Email, mails: 9),
            "una tercera frase"
        );

        await Assert.That(recovered.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task ChangeOfEmail_CountsForTheNewAddress_AndForgetsOnceItIsRight()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        using var client = app.Http();
        await GuessAsync(client, email, resets: 3);
        await app.MovedAsync(person, email);
        await GuessAsync(client, email, resets: 3);

        var reset = await client.ForgottenAsync(email);
        using var recovered = await client.ResetAsync(reset, await app.CodeAsync(email, mails: 5));

        await Assert.That(recovered.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task AccountThatIsGivenBack_StartsWithNoWrongCodes_ForACodeIsItsOnlyWayIn()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        using var client = app.Http();
        await GuessAsync(client, person.Email, resets: 4);

        var given = await app.SystemInNoTenant()
            .SendAsync<GiveAccountBack, Result>(
                new(
                    Email.Create(person.Email).Value,
                    OperatorNote.Create("Called").Value,
                    OperatorNote.Create("Eva").Value
                )
            );
        var reset = await client.ForgottenAsync(person.Email);
        using var back = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 3));

        await Assert.That(given.Error).IsNull();
        await Assert.That(back.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    /// <summary>Five wrong codes of each reset.</summary>
    private async Task GuessAsync(HttpClient client, string email, int resets)
    {
        for (var index = 0; index < resets; index++)
        {
            var reset = await client.ForgottenAsync(email);
            for (var attempt = 0; attempt < 5; attempt++)
            {
                using var wrong = await client.ResetAsync(reset, WrongOf(reset));
                await Assert.That(await wrong.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
            }
        }
    }

    private string WrongOf(Guid reset) =>
        RegistrationSteps.Wrong(app.Services.GetRequiredService<ICodes>().Of(new PasswordResetId(reset), 1).Value);
}
