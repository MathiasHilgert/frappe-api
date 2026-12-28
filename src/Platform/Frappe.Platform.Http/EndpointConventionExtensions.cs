using Frappe.Platform.Primitives;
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
        builder.WithMetadata(IfMatchMetadata.Optional, ProblemBody.Response(StatusCodes.Status412PreconditionFailed));

    /// <summary>
    /// The endpoint replaces what several people edit, so it takes <c>If-Match</c> as <see cref="WithIfMatch"/> does and
    /// answers 428 without it: forgetting it would erase the work of another in silence.
    /// </summary>
    public static TBuilder RequireIfMatch<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(
            IfMatchMetadata.Required,
            ProblemBody.Response(StatusCodes.Status412PreconditionFailed),
            ProblemBody.Response(StatusCodes.Status428PreconditionRequired)
        );

    /// <summary>
    /// The endpoint creates or charges: a request repeated with the same <c>Idempotency-Key</c> has one effect and
    /// the same response. A request without a key answers 400. One that <see cref="WorksInFoundTenant"/> keeps its keys
    /// itself, and a repeated request answers what there is now of what the first one did.
    /// </summary>
    public static TBuilder RequireIdempotency<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(
            IdempotencyMetadata.Instance,
            ProblemBody.Response(StatusCodes.Status422UnprocessableEntity)
        );

    /// <summary>
    /// The route names no tenant and its work belongs to one: the one being created, or the one of the invitation it
    /// answers. A port of the module says which, once for each request and before the unit of work opens; from there on it is
    /// as if the route had named it. The error it returns is the answer. Only for an <see cref="IGlobalEndpoint"/> whose
    /// message is <c>[Self]</c>.
    /// </summary>
    /// <param name="builder">The endpoint.</param>
    /// <param name="find">
    /// Asks the port, which reads only tables of no tenant. The handler decides again whatever it depends on: between
    /// both, somebody else may have changed it.
    /// </param>
    /// <typeparam name="TBuilder">The kind of endpoint.</typeparam>
    /// <typeparam name="TPort">The port that knows.</typeparam>
    public static TBuilder WorksInFoundTenant<TBuilder, TPort>(
        this TBuilder builder,
        Func<TPort, TenantClue, CancellationToken, ValueTask<Result<Guid>>> find
    )
        where TBuilder : IEndpointConventionBuilder
        where TPort : notnull =>
        builder.WithMetadata(FoundTenantMetadata.Of(find), ProblemBody.Response(StatusCodes.Status404NotFound));
}
