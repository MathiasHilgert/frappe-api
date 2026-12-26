using System.Diagnostics.Metrics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Frappe.Platform.Domain;

namespace Frappe.Cli.IntegrationTests;

/// <summary>The metrics the code makes.</summary>
internal static class MadeMetrics
{
    private static readonly Type[] Types =
    [
        .. Directory
            .GetFiles(AppContext.BaseDirectory, "Frappe.*.dll")
            .Select(file => System.Reflection.Assembly.Load(AssemblyName.GetAssemblyName(file)))
            .SelectMany(assembly => assembly.GetTypes()),
    ];

    /// <summary>Every name that an instrument of the platform or of a module is exported to Prometheus under.</summary>
    public static HashSet<string> Names() =>
        // The counter of a domain event exists once the event was raised, so its declaration speaks for it.
        Instruments()
            .SelectMany(Of)
            .Concat(OfDomainEvents().Select(name => Written(name) + "_total"))
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The name, the kind and the unit of every instrument that is not the counter of a domain event. Its labels are not
    /// here: they are given with each measurement, and declared nowhere.
    /// </summary>
    public static IEnumerable<string> Described()
    {
        // Another test may have raised one, and its counter is there then.
        var events = OfDomainEvents().ToHashSet(StringComparer.Ordinal);
        return Instruments()
            .Where(instrument => !events.Contains(instrument.Name))
            .Select(instrument =>
            {
                var kind = JsonNamingPolicy.SnakeCaseLower.ConvertName(instrument.GetType().Name.Split('`')[0]);
                return $"{instrument.Name} ({(instrument.Unit is { } unit ? $"{kind}, {unit}" : kind)})";
            })
            .Distinct(StringComparer.Ordinal);
    }

    private static List<Instrument> Instruments()
    {
        List<Instrument> instruments = [];
        using MeterListener listener = new();
        listener.InstrumentPublished = (instrument, _) =>
        {
            // The hosts export the meters of the platform and of the modules; the runtime publishes its own here too.
            if (!instrument.Meter.Name.StartsWith("Frappe.", StringComparison.Ordinal))
                return;

            lock (instruments)
                instruments.Add(instrument);
        };
        listener.Start();

        // An instrument exists once its class was used, and these tests use none of them.
        foreach (var type in Types.Where(MakesMetrics))
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);

        lock (instruments)
            return [.. instruments];
    }

    private static IEnumerable<string> OfDomainEvents() =>
        Types
            .Select(type => type.GetCustomAttribute<MetricAttribute>())
            .OfType<MetricAttribute>()
            .Select(metric => "frappe." + metric.Name);

    private static bool MakesMetrics(Type type) =>
        !type.ContainsGenericParameters
        && type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Any(field => field.FieldType == typeof(Meter) || field.FieldType.IsSubclassOf(typeof(Instrument)));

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
