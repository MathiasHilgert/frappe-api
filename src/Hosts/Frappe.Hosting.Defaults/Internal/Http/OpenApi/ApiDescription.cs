using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>
/// The OpenAPI document of the public API, generated from the endpoints, and Scalar to read it. Both are
/// served in Development only; the committed snapshot is what a pull request reviews.
/// </summary>
internal static class ApiDescription
{
    /// <summary>One document per API version; a new version is added here.</summary>
    public static IReadOnlyList<int> Versions { get; } = [1];

    public static string DocumentName(int version) => $"v{version}";

    public static void AddApiDescription(this IServiceCollection services)
    {
        foreach (var version in Versions)
        {
            var prefix = $"v{version}/";
            services.AddOpenApi(DocumentName(version), options =>
            {
                // The version the tools around the document read today: Scalar, oasdiff, client generators.
                options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
                options.ShouldInclude = description =>
                    description.RelativePath?.StartsWith(prefix, StringComparison.Ordinal) == true;
                options.CreateSchemaReferenceId = new SchemaNames().Of;
                options.AddSchemaTransformer<TypedIdSchemaTransformer>();
                options.AddSchemaTransformer<EnumSchemaTransformer>();
                options.AddSchemaTransformer<ValueObjectLimitsTransformer>();
                options.AddOperationTransformer<ConventionsOperationTransformer>();
                options.AddDocumentTransformer<AnswerSchemasTransformer>();
                options.AddDocumentTransformer(new DocumentShapeTransformer(version));
            });
        }
    }

    public static void MapApiDescription(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
            return;

        app.MapOpenApi();
        app.MapScalarApiReference();
    }
}
