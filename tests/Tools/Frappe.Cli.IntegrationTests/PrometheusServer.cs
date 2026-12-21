using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Frappe.Cli.Alerts;
using Frappe.Platform.Application.Abstractions;
using TUnit.Core.Interfaces;

namespace Frappe.Cli.IntegrationTests;

/// <summary>A Prometheus with the rules of the platform and of every module, and what it understands of them.</summary>
public sealed class PrometheusServer : IAsyncInitializer, IAsyncDisposable
{
    /// <summary>What <see cref="ReadByAsync"/> answers for a selector that names no metric.</summary>
    public const string Unnamed = "(a selector with no name)";

    public const string RulesFile = "/tmp/rules.yaml";

    private const string Configuration = "/tmp/prometheus.yaml";

    private const string Api = "http://localhost:9090";

    private readonly IContainer _container = new ContainerBuilder("prom/prometheus:v3.17.0")
        .WithResourceMapping(Encoding.UTF8.GetBytes($"rule_files: [\"{RulesFile}\"]\n"), FilePath.Of(Configuration))
        .WithCommand("--config.file=" + Configuration, "--web.enable-lifecycle", "--storage.tsdb.path=/prometheus")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Objective[] objectives =
        [
            .. Objective.Of(AllModules.Descriptors),
            Objective.Of("widgets", "SlowWidget", new SloAttribute { LatencyP95Ms = 1000 }),
        ];
        await CopyAsync(RulesFile, AlertRules.Write(objectives, ModuleAlert.Of(AllModules.Descriptors)));
        await RequestAsync("/-/reload", "--post-data=");
    }

    public Task CopyAsync(string path, string text) => _container.CopyAsync(Encoding.UTF8.GetBytes(text), path);

    public Task<ExecResult> PromtoolAsync(params string[] arguments) =>
        _container.ExecAsync(["promtool", .. arguments]);

    /// <summary>The expression of every rule, as Prometheus loaded it.</summary>
    public async Task<string[]> ExpressionsAsync()
    {
        using var rules = JsonDocument.Parse(await RequestAsync("/api/v1/rules"));
        return
        [
            .. rules
                .RootElement.GetProperty("data")
                .GetProperty("groups")
                .EnumerateArray()
                .SelectMany(group => group.GetProperty("rules").EnumerateArray())
                .Select(rule => rule.GetProperty("query").GetString()!),
        ];
    }

    /// <summary>The metrics an expression reads, from the tree Prometheus parses it into.</summary>
    public async Task<IReadOnlySet<string>> ReadByAsync(string expression)
    {
        using var tree = JsonDocument.Parse(
            await RequestAsync("/api/v1/parse_query?query=" + Uri.EscapeDataString(expression))
        );
        return Selectors(tree.RootElement.GetProperty("data")).Select(NameOf).ToHashSet(StringComparer.Ordinal);
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private static IEnumerable<JsonElement> Selectors(JsonElement node) =>
        node.ValueKind switch
        {
            JsonValueKind.Array => node.EnumerateArray().SelectMany(Selectors),
            JsonValueKind.Object when node.TryGetProperty("matchers", out _) => [node],
            JsonValueKind.Object => node.EnumerateObject().SelectMany(property => Selectors(property.Value)),
            _ => [],
        };

    private static string NameOf(JsonElement selector) =>
        selector
            .GetProperty("matchers")
            .EnumerateArray()
            .Where(matcher =>
                matcher.GetProperty("name").ValueEquals("__name__") && matcher.GetProperty("type").ValueEquals("=")
            )
            .Select(matcher => matcher.GetProperty("value").GetString())
            .FirstOrDefault()
        ?? Unnamed;

    private async Task<string> RequestAsync(string path, params string[] options)
    {
        var answer = await _container.ExecAsync(["wget", "-q", "-O", "-", .. options, Api + path]);
        return answer.ExitCode == 0
            ? answer.Stdout
            : throw new InvalidOperationException($"Prometheus refused {path}: {answer.Stderr}");
    }
}
