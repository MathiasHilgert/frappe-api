using Frappe.Identity.Application.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.EmailChanges.SendEmailChangeCode.SendEmailChangeCode;

namespace Frappe.Identity.Presentation.EmailChanges.SendEmailChangeCode;

internal sealed class SendEmailChangeCodeEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/me/email-changes/{emailChangeId:guid}/codes",
                async Task<Results<Accepted<EmailChangeResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid emailChangeId,
                    ICommandHandler<Command, Result<EmailChangeResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(emailChangeId)), cancellationToken);
                    return result.ToAcceptedValue();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict)
            );
}
