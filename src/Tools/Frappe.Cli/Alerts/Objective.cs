using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Modules;
using Frappe.Platform.Triggers;

namespace Frappe.Cli.Alerts;

/// <summary>The objectives one operation declares with <see cref="SloAttribute"/>.</summary>
/// <param name="Module">The module that owns the operation.</param>
/// <param name="Message">The command or query.</param>
/// <param name="Availability">The share of runs that must not fail because of us, in percent; null when not declared.</param>
/// <param name="LatencySeconds">How long 95 % of the runs may take at most; null when not declared.</param>
internal sealed record Objective(string Module, string Message, decimal? Availability, double? LatencySeconds)
{
    private const double MillisecondsPerSecond = 1000;

    public static IReadOnlyList<Objective> Of(IEnumerable<ModuleDescriptor> modules) =>
        [
            .. modules
                .SelectMany(module =>
                    module
                        .Assemblies.SelectMany(assembly => assembly.GetTypes())
                        .Select(type => (module.Name, Type: type, Slo: type.GetCustomAttribute<SloAttribute>()))
                )
                .Where(found => found.Slo is not null)
                .Select(found => Of(found.Name, found.Type.Name, found.Slo!))
                .OrderBy(objective => objective.Module, StringComparer.Ordinal)
                .ThenBy(objective => objective.Message, StringComparer.Ordinal),
        ];

    internal static Objective Of(string module, string message, SloAttribute slo)
    {
        if (slo is { Availability: 0, LatencyP95Ms: 0 })
            throw new InvalidOperationException($"{message} declares [Slo] with no objective.");

        if (slo.Availability is < 0 or >= 100)
            throw new InvalidOperationException(
                $"{message} declares an availability of {slo.Availability}: it must be below 100, because 100 leaves no budget."
            );

        double? latency = slo.LatencyP95Ms == 0 ? null : slo.LatencyP95Ms / MillisecondsPerSecond;
        if (latency is { } seconds && !TriggerLatency.BoundariesInSeconds.Contains(seconds))
            throw new InvalidOperationException(
                $"{message} declares a latency of {slo.LatencyP95Ms} ms, which the duration histogram cannot measure. Use one of: "
                    + string.Join(
                        ", ",
                        TriggerLatency.BoundariesInSeconds.Select(value => value * MillisecondsPerSecond)
                    )
                    + "."
            );

        return new(module, message, slo.Availability == 0 ? null : (decimal)slo.Availability, latency);
    }
}
