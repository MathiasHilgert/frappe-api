using Frappe.Platform.Scheduling;

namespace Frappe.Businesses.IntegrationTests.Housekeeping;

/// <summary>A request is known for a day. The business it created stays.</summary>
[ClassDataSource<HousekeepingApp>(Shared = SharedType.PerClass)]
[NotInParallel]
public sealed class DeleteOldCreationRequestsTests(HousekeepingApp app)
{
    [Test]
    [Arguments("23 hours", 1)]
    [Arguments("25 hours", 0)]
    public async Task Request_IsForgottenAfterADay_AndItsBusinessIsNot(string age, int left)
    {
        var person = Guid.CreateVersion7();
        var business = await app.NewBusinessAsync(person);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE businesses.creation_requests SET created_at = now() - interval '{age}' WHERE person_id = '{person}'"
        );

        var outcome = await app.Launcher.RunAsync(
            "businesses.delete_old_creation_requests",
            TimeProvider.System.GetUtcNow(),
            CancellationToken.None
        );

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(await CountAsync($"creation_requests WHERE person_id = '{person}'")).IsEqualTo(left);
        await Assert.That(await CountAsync($"businesses WHERE id = '{business}'")).IsEqualTo(1);
    }

    private Task<long> CountAsync(string what) =>
        app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM businesses.{what}");
}
