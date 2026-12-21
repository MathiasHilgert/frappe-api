namespace Frappe.Cli.IntegrationTests;

/// <summary>A rule on a metric nobody makes is accepted by Prometheus and never fires, so nothing else would tell.</summary>
[ClassDataSource<PrometheusServer>(Shared = SharedType.PerTestSession)]
public sealed class AlertMetricTests(PrometheusServer prometheus)
{
    /// <summary>The one metric the framework makes, and not the platform, that a rule reads.</summary>
    private const string OfTheFramework = "http_server_request_duration_seconds_count";

    [Test]
    public async Task EveryMetricAnAlertReads_IsOneTheCodeMakes()
    {
        var made = MadeMetrics.Names();
        HashSet<string> read = new(StringComparer.Ordinal);
        foreach (var expression in await prometheus.ExpressionsAsync())
            read.UnionWith(await prometheus.ReadByAsync(expression));

        var missing = read.Except([.. made, OfTheFramework], StringComparer.Ordinal);

        await Assert.That(read).Contains("frappe_geo_address_cap_near_total");
        await Assert.That(read).Contains("frappe_platform_rate_limit_fallbacks_total");
        await Assert.That(read).Contains("frappe_widgets_heartbeats_total");
        await Assert.That(missing).IsEmpty();
    }

    [Test]
    public async Task CounterOfADomainEvent_IsMade_BeforeItsFirstEvent() =>
        await Assert.That(MadeMetrics.Names()).Contains("frappe_widgets_calibration_expired_total");

    [Test]
    [Arguments("sum by (a_module) (increase(late_total{kitchen=\"a\"}[15m])) > 0", "late_total")]
    [Arguments("label_replace(late_total, 'to_label', '$1', 'from_label', '(.*)') > 0", "late_total")]
    [Arguments("late_total{code=~\"5[0-9]{2}\"} / other_total{b=\"x\"} > 1", "late_total other_total")]
    [Arguments("late_total * on (a_label) group_left other_total", "late_total other_total")]
    [Arguments("{\"late_total\"} > 0", "late_total")]
    [Arguments("{__name__=\"late_total\"} > 0", "late_total")]
    [Arguments("up == 0", "up")]
    [Arguments("{a_label=\"a\"} > 0", PrometheusServer.Unnamed)]
    [Arguments("{__name__=~\"late.*\"} > 0", PrometheusServer.Unnamed)]
    public async Task MetricsOfAnExpression_AreReadAsPrometheusReadsThem(string expression, string metrics) =>
        await Assert
            .That(string.Join(' ', (await prometheus.ReadByAsync(expression)).Order(StringComparer.Ordinal)))
            .IsEqualTo(metrics);
}
