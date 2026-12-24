using System.Net;
using Frappe.Hosting.Defaults;
using Frappe.Identity.Application.Recoveries.GiveAccountBack;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Frappe.Identity.IntegrationTests.Recoveries;

/// <summary>Somebody took an account and changed its address. Whoever runs the platform gives it back.</summary>
[ClassDataSource<IdentityApp>(Shared = SharedType.PerTestSession)]
public sealed class GiveAccountBackTests(IdentityApp app)
{
    [Test]
    public async Task Owner_GetsTheAccountBack_AndWhoeverTookItIsOut()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        var stolen = RegistrationSteps.NewAddress(PatientAllowance.Prefix);
        await app.MovedAsync(person, stolen);
        using var client = app.Http();

        var exit = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");
        using var thief = await client.SignInAsync(stolen, RegistrationSteps.Password);
        using var old = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        var reset = await client.ForgottenAsync(person.Email);
        using var back = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 3));

        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(await person.Client.IsSignedInAsync()).IsFalse();
        await Assert.That(thief.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(old.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(back.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    /// <summary>It has no password until its owner chooses one, and it is theirs all the same.</summary>
    [Test]
    public async Task TryOnAnAccountWithNoPassword_SaysWhichAccountItIs()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");
        using var client = app.Http();

        using var refused = await client.SignInAsync(person.Email, RegistrationSteps.Password);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        var told = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(concat_ws('|', entry.kind, entry.result, entry.actor_type), ',')
            FROM platform.audit_targets AS target JOIN platform.audit_entries AS entry ON entry.id = target.entry_id
            WHERE target.type = 'identity.subject' AND target.id = '{person.Id}' AND entry.action = 'identity.sign_in_with_password'
            """
        );
        await Assert.That(told).IsEqualTo("session|failure|anonymous");
    }

    [Test]
    public async Task ChangeWhoeverTookItLeftPending_DoesNotTakeItAgain()
    {
        // Its mail is a genuine one, with a button, and the owner is signed in again when they press it.
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        var trap = RegistrationSteps.NewAddress();
        var pending = await person.Client.AskedForAsync(trap);
        var trapCode = await app.CodeAsync(trap);
        await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");
        var left = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.email_changes WHERE id = '{pending}'"
        );

        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        using var back = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 3));
        using var owner = app.With(await back.TokenAsync());

        using var pressed = await owner.ConfirmEmailAsync(pending, trapCode);

        await Assert.That(await owner.IsSignedInAsync()).IsTrue();
        await Assert.That(left).IsEqualTo(0);
        await Assert.That(pressed.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ResetThatWasUsedBefore_IsNotGoodAgain_AndANewOneIs()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var used = await client.ForgottenAsync(person.Email);
        var usedCode = await app.CodeAsync(person.Email, mails: 2);
        using var recovered = await client.ResetAsync(used, usedCode);
        var taken = person with { Client = app.With(await recovered.TokenAsync()) };
        await app.MovedAsync(taken, RegistrationSteps.NewAddress());
        await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");

        using var again = await client.ResetAsync(used, usedCode, "una tercera frase");
        var reset = await client.ForgottenAsync(person.Email);
        using var back = await client.ResetAsync(reset, await app.CodeAsync(person.Email, mails: 4));

        await Assert.That(await again.CodeOfProblemAsync()).IsEqualTo("identity.code.rejected");
        await Assert.That(back.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task AccountGivenBackTwiceAtOnce_IsGivenBackOnce()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        GiveAccountBack command = new(
            Email.Create(person.Email).Value,
            OperatorNote.Create("Called").Value,
            OperatorNote.Create("Eva").Value
        );

        var outcomes = await Task.WhenAll(
            Enumerable
                .Range(0, 4)
                .Select(_ => app.SystemInNoTenant().SendAsync<GiveAccountBack, Result>(command).AsTask())
        );

        await Assert.That(outcomes.Count(one => one.Status is TriggerStatus.Succeeded)).IsEqualTo(1);
        await Assert
            .That(outcomes.Where(one => one.Value!.IsFailure).Select(one => one.Value!.Error.Code))
            .IsEquivalentTo(Enumerable.Repeat(RecoveryErrors.NothingToGiveBackCode, 3));
        var recorded = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.account_recoveries WHERE subject_id = '{person.Id}'"
        );
        var told = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM identity.outbox_messages WHERE aggregate_id = '{person.Id}' AND subject LIKE '%given_back%'"
        );
        await Assert.That(recorded).IsEqualTo(1);
        await Assert.That(told).IsEqualTo(1);
    }

    [Test]
    public async Task WhatWasDone_IsWrittenDown_AndNotInPlainText()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called on Monday", "--by", "Eva");

        var row = await app.ScalarAsOwnerAsync<string>(
            $"SELECT row_to_json(one)::text FROM identity.account_recoveries AS one WHERE subject_id = '{person.Id}'"
        );
        await Assert.That(row).IsNotNull();
        await Assert.That(row!).DoesNotContain("Called on Monday");
        await Assert.That(row).DoesNotContain("\"reason\":null");
        await Assert.That(row).DoesNotContain("\"operator\":null");
        await Assert.That(row).DoesNotContain("Eva");

        // What follows from it says that an operator started it, and never which one: a message names nobody.
        var told = await app.ScalarAsOwnerAsync<string>(
            $"SELECT concat(initiator_type, ':', initiator_id) FROM identity.outbox_messages WHERE aggregate_id = '{person.Id}' AND subject LIKE '%given_back%'"
        );
        await Assert.That(told).IsEqualTo("operator:");
    }

    [Test]
    public async Task Command_ThatDoesNotSayWhoRunsIt_DoesNothing()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        var nobody = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called");
        var blank = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", " ");

        await Assert.That(nobody).IsEqualTo(1);
        await Assert.That(blank).IsEqualTo(1);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task AccountTakenThroughSeveralAddresses_IsGivenBackFromTheFirst()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        await app.MovedAsync(person, RegistrationSteps.NewAddress());

        var exit = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");
        var again = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");

        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(again).IsEqualTo(1);
    }

    [Test]
    public async Task AfterThirtyDays_ThereIsNothingToGiveBack()
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.email_changes SET confirmed_at = now() - interval '31 days' WHERE subject_id = '{person.Id}'"
        );

        var exit = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Late", "--by", "Eva");

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    public async Task AddressSomebodyElseHasNow_IsNotTakenFromThem()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        using var client = app.Http();
        var registration = await client.RegisteredAsync(person.Email);
        using var other = await client.ConfirmAsync(registration, await app.CodeAsync(person.Email, mails: 3));

        var exit = await RunAsync("give-account-back", "--email", person.Email, "--reason", "Called", "--by", "Eva");

        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    [Arguments("give-account-back", "--email", "ana@example.com", "--reason", "Called")]
    [Arguments("give-account-back", "--email", "ana", "--reason", "Called", "--by", "Eva")]
    [Arguments("give-account-back", "ana@example.com")]
    [Arguments("give-account-back", "--email", "a@example.com", "--email", "b@example.com")]
    [Arguments("give-everything-back")]
    public async Task CommandThatIsNotWhole_DoesNothing(params string[] args) =>
        await Assert.That(await RunAsync(args)).IsEqualTo(1);

    /// <summary>The Jobs host, started with a command as somebody would on the server.</summary>
    private async Task<int> RunAsync(params string[] args)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.AddFrappeDefaults(HostRole.Jobs);
        builder.AddModules([new IdentityModule()]);
        using var host = builder.Build();
        return OperatorCommands.IsRequested(args)
            ? await OperatorCommands.RunAsync(host, args, CancellationToken.None)
            : throw new InvalidOperationException("The arguments name no command.");
    }
}
