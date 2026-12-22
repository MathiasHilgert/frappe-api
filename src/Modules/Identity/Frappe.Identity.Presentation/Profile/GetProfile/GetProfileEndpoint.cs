using Frappe.Identity.Application.Profile.GetProfile;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Identity.Application.Profile.GetProfile.GetProfile;

namespace Frappe.Identity.Presentation.Profile.GetProfile;

internal sealed class GetProfileEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/me",
                async Task<Results<Ok<ProfileResponse>, ValidationProblem, ProblemHttpResult>> (
                    IQueryHandler<Query, Result<ProfileResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Query(), cancellationToken);
                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
