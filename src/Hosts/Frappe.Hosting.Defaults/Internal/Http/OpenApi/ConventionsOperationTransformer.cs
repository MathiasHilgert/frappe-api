using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>Describes what an endpoint opted into: its name, the headers it reads and the ones it answers with.</summary>
internal sealed class ConventionsOperationTransformer : IOpenApiOperationTransformer
{
    private const string EndpointSuffix = "Endpoint";

    private static readonly string[] WaitStatuses = ["429", "503"];

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (
            metadata.OfType<MethodInfo>().FirstOrDefault() is { } method
            && EndpointPlan.FindEndpoint(method) is { } endpoint
        )
        {
            // The use case names the operation, so a generated client reads like the API: assembleWidget.
            var useCase = endpoint.Name.EndsWith(EndpointSuffix, StringComparison.Ordinal)
                ? endpoint.Name[..^EndpointSuffix.Length]
                : endpoint.Name;
            operation.OperationId = char.ToLowerInvariant(useCase[0]) + useCase[1..];
        }

        DeclareTenant(operation, context);

        // Reading changes nothing, so it never conflicts.
        if (string.Equals(context.Description.HttpMethod, HttpMethods.Get, StringComparison.Ordinal))
            operation.Responses?.Remove("409");

        if (metadata.OfType<IfMatchMetadata>().LastOrDefault() is { } expected)
        {
            var missing = expected.IsRequired ? " Without it the answer is 428, and nothing changes." : string.Empty;
            AddHeader(
                operation,
                "If-Match",
                $"The version the caller means to change: the ETag of the resource, or the version of the part of it that this changes. When it is at another one the answer is 412.{missing}",
                required: expected.IsRequired
            );
        }

        if (metadata.OfType<IdempotencyMetadata>().Any())
            DeclareKey(operation, isKeptByItsModule: metadata.OfType<FoundTenantMetadata>().Any());

        DeclareRetryAfter(operation);
        var versioned = context.Description.SupportedResponseTypes.Any(response =>
            response.Type is { } type && typeof(IVersioned).IsAssignableFrom(type)
        );
        if (versioned && operation.Responses?.TryGetValue("200", out var ok) == true && ok is OpenApiResponse response)
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.Ordinal);
            response.Headers["ETag"] = new OpenApiHeader
            {
                Description = "The version of the resource, to send back as If-Match.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            };
        }

        return Task.CompletedTask;
    }

    /// <summary>A module that keeps the key does not keep the response with it.</summary>
    private static void DeclareKey(OpenApiOperation operation, bool isKeptByItsModule)
    {
        var repeated = isKeptByItsModule
            ? "has one effect, and answers what there is now of what it did."
            : "has one effect and the same response.";
        AddHeader(
            operation,
            IdempotencyMetadata.Header,
            $"A value the caller chooses for this request. Repeating the request with the same value {repeated}",
            IdempotencyMetadata.MaxKeyLength,
            required: true
        );
    }

    /// <summary>
    /// The tenant is in every tenant route, but only the endpoints that use it bind it; the document declares it
    /// for all of them. A global route has none.
    /// </summary>
    private static void DeclareTenant(OpenApiOperation operation, OpenApiOperationTransformerContext context)
    {
        // The route is described with or without its constraint: {businessId} or {businessId:guid}.
        var inRoute = context.Description.RelativePath?.Contains(
            $"{{{TenantRoutes.Parameter}",
            StringComparison.Ordinal
        );
        operation.Parameters ??= [];
        if (
            inRoute != true
            || operation.Parameters.Any(parameter =>
                string.Equals(parameter.Name, TenantRoutes.Parameter, StringComparison.Ordinal)
            )
        )
            return;

        operation.Parameters.Insert(
            0,
            new OpenApiParameter
            {
                Name = TenantRoutes.Parameter,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
            }
        );
    }

    /// <summary>The two answers that tell a client to wait say for how long.</summary>
    private static void DeclareRetryAfter(OpenApiOperation operation)
    {
        foreach (var status in WaitStatuses)
        {
            if (operation.Responses?.TryGetValue(status, out var wait) != true || wait is not OpenApiResponse waiting)
                continue;

            waiting.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.Ordinal);
            waiting.Headers["Retry-After"] = new OpenApiHeader
            {
                Description = "The seconds to wait before sending the request again.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32" },
            };
        }
    }

    private static void AddHeader(
        OpenApiOperation operation,
        string name,
        string description,
        int? maxLength = null,
        bool required = false
    )
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(
            new OpenApiParameter
            {
                Name = name,
                In = ParameterLocation.Header,
                Required = required,
                Description = description,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = maxLength },
            }
        );
    }
}
