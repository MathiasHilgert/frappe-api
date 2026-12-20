using System.Text;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Frappe.Cli.Alerts;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Cli.IntegrationTests;

/// <summary>Prometheus itself judges the rules: that it accepts them, and that they fire when they should.</summary>
public sealed class AlertRuleTests
{
    private const string Folder = "/tmp/";

    [Test]
    public async Task Prometheus_AcceptsTheRules_AndTheyFireOnlyWhenTheyShould()
    {
        await using var prometheus = new ContainerBuilder("prom/prometheus:v3.17.0")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
            .Build();
        await prometheus.StartAsync();
        Objective[] objectives =
        [
            .. Objective.Of(AllModules.Descriptors),
            Objective.Of("widgets", "SlowWidget", new SloAttribute { LatencyP95Ms = 1000 }),
        ];
        await CopyAsync(prometheus, "rules.yaml", AlertRules.Write(objectives, ModuleAlert.Of(AllModules.Descriptors)));
        await CopyAsync(
            prometheus,
            "tests.yaml",
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "alerts.tests.yaml"))
        );

        var check = await prometheus.ExecAsync(["promtool", "check", "rules", Folder + "rules.yaml"]);
        var test = await prometheus.ExecAsync(["promtool", "test", "rules", Folder + "tests.yaml"]);

        await Assert.That(check.Stdout + check.Stderr).Contains("SUCCESS");
        await Assert.That(check.ExitCode).IsEqualTo(0);
        await Assert.That(test.Stdout + test.Stderr).Contains("SUCCESS");
        await Assert.That(test.ExitCode).IsEqualTo(0);
    }

    private static Task CopyAsync(IContainer container, string name, string text) =>
        container.CopyAsync(Encoding.UTF8.GetBytes(text), Folder + name);
}
