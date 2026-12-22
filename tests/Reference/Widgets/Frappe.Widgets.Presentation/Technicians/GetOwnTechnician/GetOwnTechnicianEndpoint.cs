using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Technicians.GetOwnTechnician;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Technicians.GetOwnTechnician.GetOwnTechnician;

namespace Frappe.Widgets.Presentation.Technicians.GetOwnTechnician;

internal sealed class GetOwnTechnicianEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/technicians/me",
                async Task<Results<Ok<TechnicianResponse>, ValidationProblem, ProblemHttpResult>> (
                    IQueryHandler<Query, Result<TechnicianResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Query(), cancellationToken);
                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
