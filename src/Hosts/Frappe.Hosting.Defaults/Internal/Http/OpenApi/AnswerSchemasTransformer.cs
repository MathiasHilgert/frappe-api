using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>
/// What is sent takes no field but its own, and the document says so. What is answered may have one more any day, and a
/// client that was told otherwise would break with it: only the schemas of a request stay closed.
/// </summary>
internal sealed class AnswerSchemasTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var sent = new HashSet<string>(StringComparer.Ordinal);
        var bodies = document
            .Paths.Values.SelectMany(path => path.Operations ?? [])
            .SelectMany(operation => operation.Value.RequestBody?.Content?.Values ?? []);
        foreach (var body in bodies)
            Collect(body.Schema, sent);

        var answered = (document.Components?.Schemas ?? new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal))
            .Where(schema => !sent.Contains(schema.Key))
            .Select(schema => schema.Value);
        foreach (var schema in answered.OfType<OpenApiSchema>())
            schema.AdditionalPropertiesAllowed = true;

        return Task.CompletedTask;
    }

    private static void Collect(IOpenApiSchema? schema, HashSet<string> sent)
    {
        if (schema is null || (schema is OpenApiSchemaReference { Reference.Id: { } name } && !sent.Add(name)))
            return;

        IEnumerable<IOpenApiSchema?> inside =
        [
            .. schema.Properties?.Values ?? [],
            .. schema.OneOf ?? [],
            .. schema.AnyOf ?? [],
            .. schema.AllOf ?? [],
            schema.Items,
            schema.AdditionalProperties,
        ];
        foreach (var one in inside)
            Collect(one, sent);
    }
}
