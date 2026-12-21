using Frappe.Cli.Alerts;

namespace Frappe.Cli.IntegrationTests;

/// <summary>A rule on a metric nobody makes is accepted by Prometheus and never fires, so nothing else would tell.</summary>
public sealed class AlertMetricTests
{
    /// <summary>The one metric the framework makes, and not the platform, that a rule reads.</summary>
    private const string OfTheFramework = "http_server_request_duration_seconds_count";

    [Test]
    public async Task EveryMetricAnAlertReads_IsOneTheCodeMakes()
    {
        var rules = AlertRules.Write(Objective.Of(AllModules.Descriptors), ModuleAlert.Of(AllModules.Descriptors));

        var read = PrometheusNames.ReadBy(rules);
        var missing = read.Except([.. PrometheusNames.Made(), OfTheFramework], StringComparer.Ordinal);

        await Assert.That(read).Contains("frappe_geo_address_cap_near_total");
        await Assert.That(read).Contains("frappe_platform_rate_limit_fallbacks_total");
        await Assert.That(read).Contains("frappe_widgets_heartbeats_total");
        await Assert.That(missing).IsEmpty();

        // A name written as a label would be read by nobody here.
        await Assert.That(rules).DoesNotContain("__name__");
    }

    [Test]
    public async Task CounterOfADomainEvent_IsMade_BeforeItsFirstEvent() =>
        await Assert.That(PrometheusNames.Made()).Contains("frappe_widgets_calibration_expired_total");

    [Test]
    [Arguments("sum by (frappe_module) (increase(frappe_orders_late_total{frappe_kitchen=\"a\"}[15m])) > 0")]
    [Arguments("label_replace(frappe_orders_late_total, \"to_label\", \"$1\", \"from_label\", \"(.*)\") > 0")]
    [Arguments("avg_over_time(frappe_orders_late_total[5m]) > 0")]
    public async Task MetricOfARule_IsRead_WithoutLabelsNorFunctions(string expression) =>
        await Assert
            .That(PrometheusNames.ReadBy($"expr: |-\n  {expression}\nsummary: \"frappe_orders_nothing\""))
            .IsEquivalentTo(["frappe_orders_late_total"]);

    [Test]
    [Arguments("increase(orders_late_total[15m]) > 0", "orders_late_total")]
    [Arguments("frappe_orders_h3_total > 0", "frappe_orders_h3_total")]
    public async Task MetricOfARule_IsRead_WholeAndWithNoPrefix(string expression, string metric) =>
        await Assert.That(PrometheusNames.ReadBy($"expr: {expression}")).IsEquivalentTo([metric]);
}
