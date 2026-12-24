namespace Frappe.Cli.IntegrationTests;

/// <summary>Prometheus itself judges the rules: that it accepts them, and that they fire when they should.</summary>
[ClassDataSource<PrometheusServer>(Shared = SharedType.PerTestSession)]
public sealed class AlertRuleTests(PrometheusServer prometheus)
{
    /// <summary>What fires in minutes, looked at every minute, and what takes days, every ten.</summary>
    private static readonly string[] Cases = ["alerts.tests.yaml", "alerts.days.tests.yaml"];

    [Test]
    public async Task Prometheus_AcceptsTheRules_AndTheyFireOnlyWhenTheyShould()
    {
        foreach (var cases in Cases)
            await prometheus.CopyAsync(
                "/tmp/" + cases,
                await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, cases))
            );

        var check = await prometheus.PromtoolAsync("check", "rules", PrometheusServer.RulesFile);
        var test = await prometheus.PromtoolAsync(["test", "rules", .. Cases.Select(cases => "/tmp/" + cases)]);

        await Assert.That(check.Stdout + check.Stderr).Contains("SUCCESS");
        await Assert.That(check.ExitCode).IsEqualTo(0);
        await Assert.That(test.Stdout + test.Stderr).Contains("SUCCESS");
        await Assert.That(test.ExitCode).IsEqualTo(0);
    }
}
