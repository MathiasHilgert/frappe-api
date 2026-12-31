using System.Net;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>From 21:00 on it is another date in UTC, and still the holiday in the branch.</summary>
[ClassDataSource<HolidayNightApp>(Shared = SharedType.PerClass)]
public sealed class LaunchedOnAHolidayNightTests(HolidayNightApp app)
{
    [Test]
    public async Task Branch_IsPutInService_WhenAnotherWasAskedAboutTonight()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        await client.WorkingAsync("Uno");
        var second = await client.ReadyAsync(await client.NewAsync("Dos"));

        using var launched = await client.ActAsync(HttpMethod.Post, second, "launch");

        await Assert.That(launched.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments("asUsual")]
    [Arguments("closed")]
    public async Task AnswerOfTonight_IsTold_WhenItsBranchIsPutInService(string answer)
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var ready = await client.ReadyAsync(await client.NewAsync("Uno"));
        using var answered = await client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR",
                key = "tonight",
                date = app.Tonight,
                branchIds = new[] { ready.Id() },
                answer,
            }
        );
        answered.EnsureSuccessStatusCode();

        using var launched = await client.ActAsync(
            HttpMethod.Post,
            await client.JsonAsync($"branches/{ready.Id()}"),
            "launch"
        );

        await Assert.That(launched.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND subject = 'frappe.branches.holiday.answered.v1'"
                )
            )
            .IsEqualTo(1L);
    }
}
