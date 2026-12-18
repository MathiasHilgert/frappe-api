using System.Text.Json.Nodes;

namespace Frappe.Cli.Contracts;

/// <summary>
/// Finds what would break whoever already reads or sends a message. Inside a version only one change is safe:
/// adding an optional property. Anything else needs a new version, published beside the old one.
/// </summary>
internal static class ContractComparer
{
    private const string Properties = "properties";
    private const string Required = "required";
    private const string Items = "items";

    /// <returns>One line per breaking change; empty when there is none.</returns>
    /// <summary>Compares two documents of <see cref="ContractDocument.Messages"/>.</summary>
    public static IReadOnlyList<string> Compare(JsonObject before, JsonObject after)
    {
        List<string> breaking = [];
        foreach (var (subject, message) in before)
        {
            if (after[subject] is not JsonObject current)
            {
                breaking.Add($"{subject}: the message was removed.");
                continue;
            }

            var wasGlobal = IsGlobal(message);
            if (wasGlobal != IsGlobal(current))
            {
                breaking.Add(
                    wasGlobal
                        ? $"{subject}: the event was global and now belongs to a tenant."
                        : $"{subject}: the event belonged to a tenant and is now global."
                );
            }

            CompareSchema(subject, message?[ContractDocument.Schema], current[ContractDocument.Schema], breaking);
        }

        return breaking;
    }

    private static void CompareSchema(string path, JsonNode? before, JsonNode? after, List<string> breaking)
    {
        if (before is not JsonObject old || after is not JsonObject current)
        {
            if (!JsonNode.DeepEquals(before, after))
                breaking.Add($"{path}: the schema changed.");

            return;
        }

        foreach (
            var keyword in old.Select(pair => pair.Key).Union(current.Select(pair => pair.Key), StringComparer.Ordinal)
        )
        {
            switch (keyword)
            {
                case Properties:
                case Required:
                    break;
                case Items:
                    CompareSchema(path + "[]", old[keyword], current[keyword], breaking);
                    break;
                default:
                    if (!JsonNode.DeepEquals(old[keyword], current[keyword]))
                        breaking.Add(
                            $"{path}: '{keyword}' changed from {Text(old[keyword])} to {Text(current[keyword])}."
                        );

                    break;
            }
        }

        CompareProperties(path, old, current, breaking);
    }

    private static void CompareProperties(string path, JsonObject before, JsonObject after, List<string> breaking)
    {
        var old = before[Properties] as JsonObject ?? [];
        var current = after[Properties] as JsonObject ?? [];
        var wasRequired = RequiredOf(before);
        var isRequired = RequiredOf(after);
        foreach (var (name, schema) in old)
        {
            var property = $"{path}.{name}";
            if (!current.ContainsKey(name))
            {
                breaking.Add($"{property}: the property was removed.");
                continue;
            }

            if (wasRequired.Contains(name) != isRequired.Contains(name))
                breaking.Add(
                    $"{property}: the property {(isRequired.Contains(name) ? "became" : "is no longer")} required."
                );

            CompareSchema(property, schema, current[name], breaking);
        }

        breaking.AddRange(
            current
                .Select(pair => pair.Key)
                .Where(name => !old.ContainsKey(name) && isRequired.Contains(name))
                .Select(name => $"{path}.{name}: a new property must be optional.")
        );
    }

    private static HashSet<string> RequiredOf(JsonObject schema) =>
        new((schema[Required] as JsonArray ?? []).Select(name => name!.GetValue<string>()), StringComparer.Ordinal);

    private static string Text(JsonNode? node) => node?.ToJsonString() ?? "nothing";

    private static bool IsGlobal(JsonNode? message) =>
        message?[ContractDocument.Global] is JsonValue value && value.TryGetValue<bool>(out var global) && global;
}
