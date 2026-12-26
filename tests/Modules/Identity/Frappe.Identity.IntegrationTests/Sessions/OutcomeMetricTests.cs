using System.Net;
using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Platform.Testing;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>
/// The metrics say how many passwords and codes were wrong, and an alert reads the one of passwords. Whoever typed the
/// right one is not among those when it could not be saved.
/// </summary>
[ClassDataSource<UnsavedApp>(Shared = SharedType.PerClass)]
[NotInParallel]
public sealed class OutcomeMetricTests(UnsavedApp app)
{
    [Test]
    public async Task SignInThatIsNotSaved_IsNoWrongPassword()
    {
        var person = await app.SignedUpAsync();
        using var client = app.Http();

        await OnlyWhatWasTypedIsMeasuredAsync(
            "sign_in",
            writes: 2,
            () => client.SignInAsync(person.Email, RegistrationSteps.Password),
            () => client.SignInAsync(person.Email, PasswordSteps.Another),
            ["Opened", "Rejected"]
        );
    }

    [Test]
    public async Task ProofThatIsNotSaved_IsNoWrongPassword()
    {
        var person = await app.SignedUpAsync();

        await OnlyWhatWasTypedIsMeasuredAsync(
            "sign_in",
            writes: 2,
            () => person.Client.ProveAsync(RegistrationSteps.Password),
            () => person.Client.ProveAsync(PasswordSteps.Another),
            ["Proven", "Rejected"]
        );
    }

    [Test]
    public async Task SessionClosedWhileItsPasswordIsChecked_IsNoWrongPassword()
    {
        var person = await app.SignedUpAsync();
        var hash = await app.ScalarAsOwnerAsync<string>(
            $"SELECT hash FROM identity.passwords WHERE id = '{person.Id}'"
        );
        app.WhileChecking[hash!] = () =>
            app.ExecuteAsOwnerAsync($"DELETE FROM identity.sessions WHERE subject_id = '{person.Id}'");
        using MetricRecorder signIns = new("frappe.identity.sign_ins", everywhere: true);

        using var proven = await person.Client.ProveAsync(RegistrationSteps.Password);

        await Assert.That(await proven.CodeOfProblemAsync()).IsEqualTo("identity.session.not_found");
        await Assert.That(signIns.Measurements).IsEmpty();
    }

    [Test]
    public async Task RegistrationThatIsNotSaved_IsNoWrongCode()
    {
        var email = RegistrationSteps.NewAddress();
        using var client = app.Http();
        var registration = await client.RegisteredAsync(email);
        var code = await app.CodeAsync(email);

        await OnlyWhatWasTypedIsMeasuredAsync(
            "code",
            writes: 2,
            () => client.ConfirmAsync(registration, code),
            () => client.ConfirmAsync(registration, RegistrationSteps.Wrong(code)),
            ["Accepted", "Refused"]
        );
    }

    [Test]
    public async Task PasswordResetThatIsNotSaved_IsNoWrongCode()
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var reset = await client.ForgottenAsync(person.Email);
        var code = await app.CodeAsync(person.Email, mails: 2);

        await OnlyWhatWasTypedIsMeasuredAsync(
            "code",
            writes: 3,
            () => client.ResetAsync(reset, code),
            () => client.ResetAsync(reset, RegistrationSteps.Wrong(code)),
            ["Accepted", "Refused"]
        );
    }

    [Test]
    public async Task ChangeOfAddressThatIsNotSaved_IsNoWrongCode()
    {
        var person = await app.SignedUpAsync();
        var email = RegistrationSteps.NewAddress();
        var change = await person.Client.AskedForAsync(email);
        var code = await app.CodeAsync(email);

        await OnlyWhatWasTypedIsMeasuredAsync(
            "code",
            writes: 2,
            () => person.Client.ConfirmEmailAsync(change, code),
            () => person.Client.ConfirmEmailAsync(change, RegistrationSteps.Wrong(code)),
            ["Accepted", "Refused"]
        );
    }

    /// <summary>The right one whose last write fails, then a wrong one, then the right one again.</summary>
    private async Task OnlyWhatWasTypedIsMeasuredAsync(
        string what,
        int writes,
        Func<Task<HttpResponseMessage>> right,
        Func<Task<HttpResponseMessage>> wrong,
        string[] outcomes
    )
    {
        using MetricRecorder measured = new($"frappe.identity.{what}s", everywhere: true);
        app.Refuse(writes);

        using var unsaved = await right();
        var afterTheFailure = measured.Measurements.Count;
        using var refused = await wrong();
        using var saved = await right();

        await Assert.That(await unsaved.CodeOfProblemAsync()).IsEqualTo(UnsavedApp.NotSavedCode);
        await Assert.That(afterTheFailure).IsEqualTo(0);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(saved.IsSuccessStatusCode).IsTrue();
        await Assert
            .That(measured.Measurements.Select(one => one.Labels[$"frappe.identity.{what}.outcome"]))
            .IsEquivalentTo(outcomes);
    }
}
