using Frappe.Businesses.Application.Invitations.LookUpInvitation;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Invitations.LookUpInvitation.LookUpInvitation;

namespace Frappe.Businesses.Presentation.Invitations.LookUpInvitation;

/// <summary>The token goes in the body: an address is written down by every server it goes through.</summary>
internal sealed class LookUpInvitationEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/owner-invitations/lookup",
                async Task<Results<Ok<InvitationDetails>, ValidationProblem, ProblemHttpResult>> (
                    InvitationTokenRequest request,
                    HttpResponse response,
                    ICurrentLocale current,
                    IQueryHandler<Query, Result<InvitationDetails>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var token = request.ToToken();
                    if (token.IsFailure)
                        return token.ToValidationProblem();

                    var result = await handler.Handle(new(token.Value), cancellationToken);
                    if (result.IsSuccess)
                        response.Headers.ContentLanguage = current.Reader.Value;

                    return result.ToOk();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
