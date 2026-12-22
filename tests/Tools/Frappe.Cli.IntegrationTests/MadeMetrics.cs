using System.Diagnostics.Metrics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Frappe.Platform.Domain;

namespace Frappe.Cli.IntegrationTests;

/// <summary>The metrics the code makes, by the name each has in Prometheus.</summary>
internal static class MadeMetrics
{
    /// <summary>Every name that an instrument of the platform or of a module is exported under.</summary>
    public static HashSet<string> Names()
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        using MeterListener listener = new();
        listener.InstrumentPublished = (instrument, _) =>
        {
            // The hosts export the meters of the platform and of the modules; the runtime publishes its own here too.
            if (!instrument.Meter.Name.StartsWith("Frappe.", StringComparison.Ordinal))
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
                    .Select(metric => Written("frappe." + metric.Name) + "_total")
            );

        return names;
    }

    private static bool HasAMeter(Type type) =>
        !type.ContainsGenericParameters
        && type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Any(field => field.FieldType == typeof(Meter));

    /// <summary>As the OpenTelemetry exporter writes them: dots as underscores, then the unit, then the kind.</summary>
    private static IEnumerable<string> Of(Instrument instrument)
    {
        var unit = instrument.Unit switch
        {
            null => string.Empty,
            "s" => "_seconds",
            "By" => "_bytes",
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

    /// <summary>The exporter writes a suffix once, at the end, wherever the name has it: an alert would miss it.</summary>
    private static string Written(string name) =>
        name.Split('.', '_').Any(word => word is "total" or "seconds")
            ? throw new NotSupportedException($"{name} has a word that Prometheus adds at the end: name it without.")
            : name.Replace('.', '_');
}
