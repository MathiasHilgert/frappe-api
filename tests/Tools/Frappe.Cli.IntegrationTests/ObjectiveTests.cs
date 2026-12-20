using Frappe.Cli.Alerts;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Cli.IntegrationTests;

public sealed class ObjectiveTests
{
    [Test]
    public async Task LatencyTheHistogramCannotMeasure_IsRefused_AndTheMessageOffersOnesItCan()
    {
        var failure = await Assert
            .That(() => Objective.Of("widgets", "AssembleWidget", new SloAttribute { LatencyP95Ms = 333 }))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("333 ms").And.Contains("300");
    }

    [Test]
    [Arguments(100)]
    [Arguments(-1)]
    [Arguments(0)]
    public async Task AvailabilityThatLeavesNoBudget_IsRefused(double availability) =>
        await Assert
            .That(() => Objective.Of("widgets", "AssembleWidget", new SloAttribute { Availability = availability }))
            .Throws<InvalidOperationException>();

    [Test]
    public async Task OnlyTheDeclaredObjective_GetsAlerts()
    {
        var rules = AlertRules.Write(
            [Objective.Of("widgets", "AssembleWidget", new SloAttribute { Availability = 99 })],
            []
        );

        await Assert.That(rules).Contains("FrappeAvailabilityBurn").And.DoesNotContain("FrappeLatencyBurn");
    }
}
