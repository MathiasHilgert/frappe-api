using System.Net;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A database has so many connections for every host. A crowd at one of them leaves the others theirs.</summary>
[ClassDataSource<BudgetApp>(Shared = SharedType.PerClass)]
public sealed class ConnectionBudgetTests(BudgetApp app)
{
    private const int Crowd = 100;

    [Test]
    public async Task CrowdOfRequests_WaitsForAConnection_AndTakesNoMoreThanItsHostHas()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        var answers = await Task.WhenAll(
            Enumerable
                .Range(0, Crowd)
                .Select(async number =>
                {
                    using var response = await client.PostOnceAsync(
                        "widgets",
                        new { name = $"Sprocket {number}", parts = new[] { new { name = "Bolt", quantity = 4 } } }
                    );
                    return response.StatusCode;
                })
        );

        await Assert.That(answers).ContainsOnly(answer => answer == HttpStatusCode.Created);
        // The pool keeps for minutes the ones it opened, so they are all still there to be counted.
        await Assert.That(await app.CountConnectionsAsync()).IsLessThanOrEqualTo(BudgetApp.Most);
    }
}
