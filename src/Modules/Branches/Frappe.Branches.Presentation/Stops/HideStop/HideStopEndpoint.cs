using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Stops.HideStop.HideStop;

namespace Frappe.Branches.Presentation.Stops.HideStop;

internal sealed class HideStopEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
            "/branches/{branchId}/stops/{stopId}/publication",
            async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                BranchId branchId,
                StopId stopId,
                ICommandHandler<Command, Result> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Command(branchId, stopId), cancellationToken);
                return result.ToNoContent();
            }
        );
}
