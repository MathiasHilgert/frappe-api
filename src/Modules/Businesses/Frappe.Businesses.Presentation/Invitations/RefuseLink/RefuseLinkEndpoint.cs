using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Invitations.RefuseLink.RefuseLink;

namespace Frappe.Businesses.Presentation.Invitations.RefuseLink;

/// <summary>For whoever has the link and no account.</summary>
internal sealed class RefuseLinkEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/owner-invitations/refusal",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    InvitationTokenRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var token = request.ToToken();
                    if (token.IsFailure)
                        return token.ToValidationProblem();

                    var result = await handler.Handle(new(token.Value), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
