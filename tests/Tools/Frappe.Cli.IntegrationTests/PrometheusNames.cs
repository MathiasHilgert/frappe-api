using System.Diagnostics.Metrics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Frappe.Platform.Domain;

namespace Frappe.Cli.IntegrationTests;

/// <summary>The names metrics have in Prometheus: those the code makes, and those a rule reads.</summary>
internal static partial class PrometheusNames
{
    /// <summary>Every name that an instrument of the platform or of a module is exported under.</summary>
    public static HashSet<string> Made()
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        using MeterListener listener = new();
        listener.InstrumentPublished = (instrument, _) =>
        {
            // The runtime and the framework publish theirs here too.
            if (!instrument.Name.StartsWith("frappe.", StringComparison.Ordinal))
                return;

            lock (names)
                names.UnionWith(Of(instrument));
        };
        listener.Start();

        var types = Directory
            .GetFiles(AppContext.BaseDirectory, "Frappe.*.dll")
            .Select(file => System.Reflection.Assembly.Load(AssemblyName.GetAssemblyName(file)))
            .SelectMany(assembly => assembly.GetTypes())
            .ToArray();

        // An instrument exists once its class was used, and these tests use none of them.
        foreach (var type in types.Where(HasAMeter))
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);

        // The counter of a domain event exists once the event was raised, so its declaration speaks for it.
        lock (names)
            names.UnionWith(
                types
                    .Select(type => type.GetCustomAttribute<MetricAttribute>())
                    .OfType<MetricAttribute>()
                    .Select(metric => $"frappe_{Written(metric.Name)}_total")
            );

        return names;
    }

    /// <summary>The metrics the expressions of a rules file read, whoever makes them, with no labels.</summary>
    public static HashSet<string> ReadBy(string rules) =>
        Metric()
            .Matches(Labels().Replace(string.Join('\n', rules.Split('\n').Where(IsExpression)), " "))
            .Select(match => match.Value)
            .ToHashSet(StringComparer.Ordinal);

    private static bool HasAMeter(Type type) =>
        !type.ContainsGenericParameters
        && type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Any(field => field.FieldType == typeof(Meter));

    private static bool IsExpression(string line) =>
        !line.TrimStart().StartsWith("summary:", StringComparison.Ordinal) && line.TrimStart() is not ['#', ..];

    /// <summary>As the OpenTelemetry exporter writes them: dots as underscores, then the unit, then the kind.</summary>
    private static IEnumerable<string> Of(Instrument instrument)
    {
        var unit = instrument.Unit switch
        {
            null => string.Empty,
            "s" => "_seconds",
            _ => throw new NotSupportedException($"How is the unit of {instrument.Name} written in Prometheus?"),
        };
        var name = Written(instrument.Name) + unit;
        var kind = instrument.GetType().GetGenericTypeDefinition();
        if (kind == typeof(Counter<>) || kind == typeof(ObservableCounter<>))
            return [name + "_total"];

        if (kind == typeof(Histogram<>))
            return [name + "_bucket", name + "_count", name + "_sum"];

        return kind == typeof(Gauge<>) || kind == typeof(ObservableGauge<>)
            ? [name]
            : throw new NotSupportedException($"How is the kind of {instrument.Name} written in Prometheus?");
    }

    private static string Written(string name) => name.Replace('.', '_');

    [GeneratedRegex(
        @"\{[^}]*\}|""[^""]*""|\b(by|without|on|ignoring|group_left|group_right)\s*\([^)]*\)",
        RegexOptions.ExplicitCapture,
        1000
    )]
    private static partial Regex Labels();

    [GeneratedRegex(@"\b[a-z][a-z0-9]*_[a-z0-9_]+\b(?!\s*\()", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Metric();
}
