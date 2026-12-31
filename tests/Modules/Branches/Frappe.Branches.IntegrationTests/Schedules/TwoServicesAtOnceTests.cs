using System.Net;

namespace Frappe.Branches.IntegrationTests.Schedules;

/// <summary>Two ways of serving written in one word are none, and never a third one.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class TwoServicesAtOnceTests(BranchesApp app)
{
    private static readonly string[] Every = ["eatIn", "pickup", "delivery"];

    [Test]
    [Arguments("pauses", "eatIn, pickup")]
    [Arguments("pauses", "all, delivery")]
    [Arguments("extra-openings", "eatIn, pickup")]
    public async Task TwoServices_AreRefused(string act, string service)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync("Uno");
        using var edited = await client.EditAsync(branch, new { offers = Every });
        edited.EnsureSuccessStatusCode();

        using var refused = await client.PostAsync(branch, act, new { service, minutes = 5 });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.service.unknown");
    }
}
