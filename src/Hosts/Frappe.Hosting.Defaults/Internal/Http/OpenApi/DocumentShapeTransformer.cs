using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>
/// Makes the document the same wherever it is generated: no server address, paths in one order. Its diff then
/// shows a change of the contract and nothing else.
/// </summary>
internal sealed class DocumentShapeTransformer(int version) : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        document.Info = new OpenApiInfo { Title = "Frappe API", Version = ApiDescription.DocumentName(version) };
        document.Servers = [];

        var sorted = new OpenApiPaths();
        foreach (var (path, item) in document.Paths.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            sorted.Add(path, item);

        document.Paths = sorted;
        return Task.CompletedTask;
    }
}
