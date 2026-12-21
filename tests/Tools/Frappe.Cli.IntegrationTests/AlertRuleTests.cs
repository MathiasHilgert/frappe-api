namespace Frappe.Cli.IntegrationTests;

/// <summary>Prometheus itself judges the rules: that it accepts them, and that they fire when they should.</summary>
[ClassDataSource<PrometheusServer>(Shared = SharedType.PerTestSession)]
public sealed class AlertRuleTests(PrometheusServer prometheus)
{
    private const string Cases = "/tmp/tests.yaml";

    [Test]
    public async Task Prometheus_AcceptsTheRules_AndTheyFireOnlyWhenTheyShould()
    {
        await prometheus.CopyAsync(
            Cases,
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "alerts.tests.yaml"))
        );

        var check = await prometheus.PromtoolAsync("check", "rules", PrometheusServer.RulesFile);
        var test = await prometheus.PromtoolAsync("test", "rules", Cases);

        await Assert.That(check.Stdout + check.Stderr).Contains("SUCCESS");
        await Assert.That(check.ExitCode).IsEqualTo(0);
        await Assert.That(test.Stdout + test.Stderr).Contains("SUCCESS");
        await Assert.That(test.ExitCode).IsEqualTo(0);
    }
}
