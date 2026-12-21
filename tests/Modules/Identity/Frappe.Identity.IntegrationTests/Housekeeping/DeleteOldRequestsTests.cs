using Frappe.Identity.IntegrationTests.EmailChanges;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Scheduling;

namespace Frappe.Identity.IntegrationTests.Housekeeping;

/// <summary>What is no longer of use is deleted, and nothing else.</summary>
[ClassDataSource<HousekeepingApp>(Shared = SharedType.PerClass)]
[NotInParallel]
public sealed class DeleteOldRequestsTests(HousekeepingApp app)
{
    [Test]
    [Arguments("registrations", "25 hours", 0)]
    [Arguments("registrations", "23 hours", 1)]
    [Arguments("password_resets", "25 hours", 0)]
    [Arguments("password_resets", "23 hours", 1)]
    [Arguments("email_changes", "25 hours", 0)]
    [Arguments("email_changes", "23 hours", 1)]
    public async Task RequestNobodyConfirmed_IsDeletedAfterADay(string table, string age, int left)
    {
        var person = await app.SignedUpAsync(PatientAllowance.Prefix);
        using var client = app.Http();
        var id = table switch
        {
            "registrations" => await client.RegisteredAsync(RegistrationSteps.NewAddress()),
            "password_resets" => await client.ForgottenAsync(person.Email),
            _ => await person.Client.AskedForAsync(RegistrationSteps.NewAddress()),
        };
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.{table} SET code_sent_at = now() - interval '{age}' WHERE id = '{id}'"
        );

        await CleanAsync();

        await Assert
            .That(await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM identity.{table} WHERE id = '{id}'"))
            .IsEqualTo(left);
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();
    }

    [Test]
    [Arguments("29 days", 1)]
    [Arguments("31 days", 0)]
    public async Task PreviousAddress_IsKeptWhileTheAccountCanBeGivenBack(string age, int left)
    {
        var person = await app.SignedUpAsync();
        await app.MovedAsync(person, RegistrationSteps.NewAddress());
        await app.ExecuteAsOwnerAsync(
            $"UPDATE identity.email_changes SET code_sent_at = now() - interval '{age}', confirmed_at = now() - interval '{age}' WHERE subject_id = '{person.Id}'"
        );

        await CleanAsync();

        await Assert.That(await CountAsync("email_changes", person.Id)).IsEqualTo(left);
    }

    [Test]
    [Arguments("last_used_at = now() - interval '36 days'", 1)]
    [Arguments("last_used_at = now() - interval '38 days'", 0)]
    [Arguments("opened_at = now() - interval '59 days'", 1)]
    [Arguments("opened_at = now() - interval '61 days'", 0)]
    public async Task SessionThatEnded_IsDeletedAMonthLater(string change, int left)
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync($"UPDATE identity.sessions SET {change} WHERE subject_id = '{person.Id}'");

        await CleanAsync();

        await Assert.That(await CountAsync("sessions", person.Id)).IsEqualTo(left);
    }

    [Test]
    [Arguments("29 days", 1)]
    [Arguments("31 days", 0)]
    public async Task SessionsThatAllEndedAtOnce_AreDeletedAMonthLater(string age, int left)
    {
        var person = await app.SignedUpAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE identity.subjects SET sessions_valid_from = now() - interval '{age}' WHERE id = '{person.Id}';
            UPDATE identity.sessions SET proven_at = now() - interval '{age}' - interval '1 hour' WHERE subject_id = '{person.Id}';
            """
        );

        await CleanAsync();

        await Assert.That(await CountAsync("sessions", person.Id)).IsEqualTo(left);
    }

    private async Task CleanAsync() =>
        await Assert
            .That(
                await app.Launcher.RunAsync(
                    "identity.delete_old_requests",
                    TimeProvider.System.GetUtcNow(),
                    CancellationToken.None
                )
            )
            .IsEqualTo(JobOutcome.Completed);

    private Task<long> CountAsync(string table, Guid subject) =>
        app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM identity.{table} WHERE subject_id = '{subject}'");
}
