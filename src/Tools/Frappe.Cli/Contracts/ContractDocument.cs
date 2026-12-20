using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence.Internal;

namespace Frappe.Cli.Contracts;

/// <summary>What the modules promise to whoever is outside them, as text that shows a change as a diff.</summary>
internal static class ContractDocument
{
    public const string Schema = "schema";

    /// <summary>Marks an event that belongs to no tenant.</summary>
    public const string Global = "global";

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // What is written, not what is tolerated on reading: a number is never described as a string too.
    private static readonly JsonSerializerOptions Written = new(MessageJson.Options)
    {
        NumberHandling = JsonNumberHandling.Strict,
    };

    static ContractDocument() => Written.MakeReadOnly(populateMissingResolver: true);

    /// <summary>The JSON schema of every integration event and asynchronous command, by subject.</summary>
    public static JsonObject Messages(IEnumerable<ModuleDescriptor> modules)
    {
        JsonSchemaExporterOptions options = new() { TreatNullObliviousAsNonNullable = true };
        JsonObject messages = [];
        foreach (var message in Described(modules).Where(message => message.Kind != MessageKind.Internal))
        {
            var contract = new JsonObject { ["kind"] = message.Kind == MessageKind.Event ? "event" : "command" };

            // Written only when true, so the contracts that exist read as they did.
            if (message.IsGlobal)
                contract[Global] = true;

            contract[Schema] = Written.GetJsonSchemaAsNode(message.ClrType, options);
            messages[message.Subject] = contract;
        }

        return messages;
    }

    /// <summary>Every subject the modules use, the module-private ones included.</summary>
    public static IReadOnlyList<string> Subjects(IEnumerable<ModuleDescriptor> modules) =>
        [.. Described(modules).Select(message => message.Subject)];

    /// <summary>The business metrics, as their readers query them: the name, then the labels.</summary>
    public static IReadOnlyList<string> Metrics(IEnumerable<ModuleDescriptor> modules) =>
        [
            .. modules
                .SelectMany(module => module.Assemblies)
                .SelectMany(assembly => assembly.GetTypes())
                .Select(type => type.GetCustomAttribute<MetricAttribute>())
                .OfType<MetricAttribute>()
                .Select(metric =>
                    DomainEventMetrics.Prefix
                    + metric.Name
                    + string.Concat(metric.Labels.Select(label => $" [{Naming.SnakeCase(label)}]"))
                )
                .Order(StringComparer.Ordinal),
        ];

    public static string Write(JsonNode document) => document.ToJsonString(Indented) + "\n";

    private static IEnumerable<MessageDescriptor> Described(IEnumerable<ModuleDescriptor> modules) =>
        modules
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type =>
                type is { IsClass: true, IsAbstract: false }
                && (
                    type.IsDefined(typeof(Frappe.Platform.Contracts.EventAttribute), inherit: false)
                    || type.IsDefined(typeof(Frappe.Platform.Contracts.CommandAttribute), inherit: false)
                    || type.IsDefined(typeof(InternalMessageAttribute), inherit: false)
                )
            )
            .Select(MessageDescriptor.Of)
            .OrderBy(message => message.Subject, StringComparer.Ordinal);
}
