using System.Reflection;
using System.Text.RegularExpressions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Modules;

namespace Frappe.Cli.Alerts;

/// <summary>An alert a module declares with <see cref="AlertAttribute"/>.</summary>
/// <param name="Module">The module that owns the alert.</param>
/// <param name="Rule">The rule Prometheus gets.</param>
internal sealed partial record ModuleAlert(string Module, AlertRule Rule)
{
    private const string CounterSuffix = "_total";

    public static IReadOnlyList<ModuleAlert> Of(IEnumerable<ModuleDescriptor> modules) =>
        [
            .. modules
                .SelectMany(module =>
                    module
                        .Assemblies.SelectMany(assembly => assembly.GetTypes())
                        .SelectMany(type => type.GetCustomAttributes<AlertAttribute>())
                        .Select(alert => Of(module.Name, alert))
                )
                .OrderBy(alert => alert.Module, StringComparer.Ordinal)
                .ThenBy(alert => alert.Rule.Name, StringComparer.Ordinal),
        ];

    internal static ModuleAlert Of(string module, AlertAttribute alert)
    {
        // The name says whose alert it is wherever it is read: a notification carries the name, not the group. A
        // module is named in lower case, so the name tells its words apart as it likes: FrappeGiftCardsLate.
        var owner = "Frappe" + module.Replace("-", string.Empty, StringComparison.Ordinal);
        if (
            !AlertName().IsMatch(alert.Name)
            || !alert.Name.StartsWith("Frappe", StringComparison.Ordinal)
            || !alert.Name.StartsWith(owner, StringComparison.OrdinalIgnoreCase)
            || alert.Name.Length == owner.Length
            || char.IsLower(alert.Name[owner.Length])
        )
            throw new InvalidOperationException(
                $"The alert {alert.Name} of the module '{module}' must be named Frappe, the module and what it tells:"
                    + $" Frappe{Capitalized(owner["Frappe".Length..])}Late."
            );

        if (string.IsNullOrWhiteSpace(alert.Grows) == string.IsNullOrWhiteSpace(alert.Expression))
            throw new InvalidOperationException(
                $"The alert {alert.Name} must say what it watches in one way: a counter that grows, or an expression."
            );

        if (!Duration().IsMatch(alert.For) || !Duration().IsMatch(alert.Window))
            throw new InvalidOperationException(
                $"The alert {alert.Name} waits or looks back for a time Prometheus cannot read: write it as 15m or 1h."
            );

        // The summary is written between quotes in the rules file, where a backslash starts an escape.
        if (alert.Summary.AsSpan().ContainsAny('"', '\\', '\n'))
            throw new InvalidOperationException(
                $"The summary of the alert {alert.Name} is one line with no quotes and no backslashes."
            );

        var expression = alert.Expression?.Trim();
        if (alert.Grows is { } counter)
        {
            var by = string.Join(", ", alert.By.Select(Prometheus));
            expression = AlertRules.Grew(Prometheus(counter) + CounterSuffix, by, alert.Window);
        }

        var severity = alert.Severity == AlertSeverity.Page ? AlertRules.Page : AlertRules.Ticket;
        return new(module, new(alert.Name, expression!, alert.For, severity, alert.Summary));
    }

    /// <summary>The name Prometheus gives what OpenTelemetry names with dots.</summary>
    private static string Prometheus(string name) => name.Replace('.', '_');

    private static string Capitalized(string word) =>
        word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    [GeneratedRegex("^[A-Z][A-Za-z0-9]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AlertName();

    [GeneratedRegex("^[0-9]+[smhdw]$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Duration();
}
