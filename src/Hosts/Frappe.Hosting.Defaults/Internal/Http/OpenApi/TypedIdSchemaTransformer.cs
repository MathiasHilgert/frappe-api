using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>A typed id is a UUID on the wire, in a body, a route or a query.</summary>
internal sealed class TypedIdSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        var bound = context.ParameterDescription?.Type;
        if (
            !TypedIdJsonConverterFactory.IsTypedId(type)
            && (bound is null || !TypedIdJsonConverterFactory.IsTypedId(bound))
        )
            return Task.CompletedTask;

        schema.Type = JsonSchemaType.String;
        schema.Format = "uuid";
        schema.Properties = null;
        schema.Required = null;
        return Task.CompletedTask;
    }
}
