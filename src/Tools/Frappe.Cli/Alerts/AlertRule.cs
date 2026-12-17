namespace Frappe.Cli.Alerts;

/// <summary>One Prometheus alerting rule.</summary>
internal sealed record AlertRule(string Name, string Expression, string For, string Severity, string Summary)
{
    public IReadOnlyList<(string Name, string Value)> Labels { get; init; } = [];
}
