using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Schedules.EndLiveChange.EndLiveChange;

namespace Frappe.Branches.Presentation.Schedules.EndLiveChange;

internal sealed class EndPauseEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/branches/{branchId}/pauses/{changeId}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    BranchId branchId,
                    LiveChangeId changeId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new Command(branchId, changeId, IsOpen: false),
                        cancellationToken
                    );
                    return result.ToNoContent();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
