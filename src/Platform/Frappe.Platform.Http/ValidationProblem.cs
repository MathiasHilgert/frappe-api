using System.Reflection;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace Frappe.Platform.Http;

/// <summary>
/// A 400 that lists every invalid field with its path, code, title and detail. The framework's own validation problem
/// writes a dictionary of messages instead, so the platform has this one.
/// </summary>
public sealed class ValidationProblem
    : IResult,
        IEndpointMetadataProvider,
        IStatusCodeHttpResult,
        IContentTypeHttpResult,
        IValueHttpResult,
        IValueHttpResult<ProblemDetails>
{
    internal ValidationProblem(Error error) => ProblemDetails = error.ToProblem();

    public ProblemDetails ProblemDetails { get; }

    public int? StatusCode => StatusCodes.Status400BadRequest;

    public string ContentType => "application/problem+json";

    object? IValueHttpResult.Value => ProblemDetails;

    ProblemDetails? IValueHttpResult<ProblemDetails>.Value => ProblemDetails;

    public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Metadata.Add(
            new ProducesResponseTypeMetadata(
                StatusCodes.Status400BadRequest,
                typeof(ValidationProblemBody),
                ["application/problem+json"]
            )
        );
    }

    public Task ExecuteAsync(HttpContext httpContext) => TypedResults.Problem(ProblemDetails).ExecuteAsync(httpContext);
}
