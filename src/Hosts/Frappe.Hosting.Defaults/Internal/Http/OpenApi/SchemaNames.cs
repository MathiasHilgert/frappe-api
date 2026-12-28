using System.Collections.Concurrent;
using System.Text.Json.Serialization.Metadata;
using Frappe.Platform.Domain;
using Microsoft.AspNetCore.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>
/// What each type is called in the document. The framework takes the name of the class alone, so two modules with one of
/// the same name would leave a single schema, and one of the two would be described as the other. The ids of two modules
/// are written the same, and share theirs.
/// </summary>
internal sealed class SchemaNames
{
    private readonly ConcurrentDictionary<string, Type> _types = new(StringComparer.Ordinal);

    public string? Of(JsonTypeInfo described)
    {
        if (OpenApiOptions.CreateDefaultSchemaReferenceId(described) is not { } name)
            return null;

        var type = Nullable.GetUnderlyingType(described.Type) ?? described.Type;
        var owner = _types.GetOrAdd(name, type);
        if (owner == type || (IsId(owner) && IsId(type)))
            return name;

        throw new InvalidOperationException(
            $"{owner.FullName} and {type.FullName} are both called '{name}' in the description of the API, which would keep one of them. Rename one."
        );
    }

    /// <summary>What <see cref="TypedIdJsonConverterFactory"/> writes as the id alone.</summary>
    private static bool IsId(Type type) => type.IsValueType && typeof(IValueObject<Guid>).IsAssignableFrom(type);
}
