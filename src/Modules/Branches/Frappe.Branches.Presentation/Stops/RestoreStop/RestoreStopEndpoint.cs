using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Stops.RestoreStop.RestoreStop;

namespace Frappe.Branches.Presentation.Stops.RestoreStop;

internal sealed class RestoreStopEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/branches/{branchId}/stops/{stopId}/cancellations/{date}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    BranchId branchId,
                    StopId stopId,
                    DateOnly date,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(branchId, stopId, date), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
