using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Reflection;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Counts the domain events marked <see cref="MetricAttribute"/>. The labels are read while the unit of work is
/// open, so a property that throws fails the change; the counter moves only once the change is committed.
/// </summary>
internal static class DomainEventMetrics
{
    public const string MeterName = "Frappe.Platform.DomainEvents";

    /// <summary>What the platform puts before every name a module writes.</summary>
    public const string Prefix = "frappe.";

    private static readonly Meter Meter = new(MeterName);

    private static readonly ConcurrentDictionary<Type, Plan?> Plans = new();

    /// <summary>What to run once the event is a fact, or <see langword="null"/> when the event is not counted.</summary>
    public static Action? CounterOf(IDomainEvent domainEvent)
    {
        if (Plans.GetOrAdd(domainEvent.GetType(), PlanFor) is not { } plan)
            return null;

        TagList labels = default;
        foreach (var (name, property) in plan.Labels)
            labels.Add(name, Text(property.GetValue(domainEvent)));

        return () => plan.Counter.Add(1, labels);
    }

    private static Plan? PlanFor(Type type)
    {
        if (type.GetCustomAttribute<MetricAttribute>() is not { } metric)
            return null;

        return new Plan(
            Meter.CreateCounter<long>(Prefix + metric.Name),
            [
                .. metric.Labels.Select(label =>
                    (
                        Naming.SnakeCase(label),
                        type.GetProperty(label)
                            ?? throw new InvalidOperationException(
                                $"{type.Name} declares the metric label '{label}' and has no such property."
                            )
                    )
                ),
            ]
        );
    }

    private static string Text(object? value) =>
        Naming.SnakeCase(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);

    private sealed record Plan(Counter<long> Counter, IReadOnlyList<(string Name, PropertyInfo Property)> Labels);
}
