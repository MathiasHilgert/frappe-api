using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Frappe.Platform.Http;

/// <summary>What an endpoint opts into, declared where it is mapped.</summary>
public static class EndpointConventionExtensions
{
    /// <summary>
    /// The endpoint changes one aggregate and takes the version the caller expects from <c>If-Match</c>; it
    /// answers 412 when the aggregate is at another version. Without the header a concurrent change still fails
    /// with 409.
    /// </summary>
    public static TBuilder WithIfMatch<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(IfMatchMetadata.Instance, ProblemBody.Response(StatusCodes.Status412PreconditionFailed));

    /// <summary>
    /// The endpoint creates or charges: a request repeated with the same <c>Idempotency-Key</c> has one effect and
    /// the same response. A request without a key answers 400.
    /// </summary>
    public static TBuilder RequireIdempotency<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(
            IdempotencyMetadata.Instance,
            ProblemBody.Response(StatusCodes.Status422UnprocessableEntity)
        );
}
