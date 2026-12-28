using Frappe.Businesses.Application.Invitations.ListOwnerInvitations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Invitations.ListOwnerInvitations.ListOwnerInvitations;

namespace Frappe.Businesses.Presentation.Invitations.ListOwnerInvitations;

internal sealed class ListOwnerInvitationsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/owner-invitations",
            async Task<Results<Ok<OpenInvitations>, ValidationProblem, ProblemHttpResult>> (
                IQueryHandler<Query, Result<OpenInvitations>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new(), cancellationToken);
                return result.ToOk();
            }
        );
}
