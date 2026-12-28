using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>
/// A closed list of values is text on the wire. Whether a property may be null is said where it is used: a list that
/// also held null would match both branches of that property, and one value must match one.
/// </summary>
internal sealed class EnumSchemaTransformer : IOpenApiSchemaTransformer
{
    public async Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        if (!type.IsEnum || schema.Enum is null)
            return;

        schema.Type = JsonSchemaType.String;
        schema.Enum = [.. schema.Enum.Where(value => value is not null && !JsonNullSentinel.IsJsonNullSentinel(value))];

        // What the code says of it is known by the type alone, and the first property that uses it may be optional.
        if (type != context.JsonTypeInfo.Type)
            schema.Description ??= (await context.GetOrCreateSchemaAsync(type, null, cancellationToken)).Description;
    }
}
