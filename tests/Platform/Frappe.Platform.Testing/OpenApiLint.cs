using System.Text.Json;

namespace Frappe.Platform.Testing;

/// <summary>Rules over a generated OpenAPI document that the generator cannot enforce.</summary>
public static class OpenApiLint
{
    /// <summary>
    /// The schemas that flatten a reference into sibling <c>&lt;x&gt;Id</c> and <c>&lt;x&gt;Name</c>
    /// properties. A reference is one nested object: <c>"category": { "id": "...", "name": "..." }</c>.
    /// </summary>
    public static IReadOnlyList<string> FlattenedReferences(JsonElement document)
    {
        List<string> found = [];
        if (
            !document.TryGetProperty("components", out var components)
            || !components.TryGetProperty("schemas", out var schemas)
        )
            return found;

        foreach (var schema in schemas.EnumerateObject())
            Visit(schema.Name, schema.Value, found);

        return found;
    }

    private static void Visit(string path, JsonElement schema, List<string> found)
    {
        if (schema.ValueKind != JsonValueKind.Object)
            return;

        if (schema.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(
                properties.EnumerateObject().Select(property => property.Name),
                StringComparer.Ordinal
            );
            foreach (var name in names.Where(name => name.Length > 2 && name.EndsWith("Id", StringComparison.Ordinal)))
            {
                var reference = name[..^2];
                if (names.Contains(reference + "Name"))
                    found.Add($"{path}: {name} + {reference}Name");
            }

            foreach (var property in properties.EnumerateObject())
                Visit($"{path}.{property.Name}", property.Value, found);
        }

        if (schema.TryGetProperty("items", out var items))
            Visit($"{path}[]", items, found);
    }
}
