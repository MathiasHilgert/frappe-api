using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Branches.TakeBackLastDay.TakeBackLastDay;

namespace Frappe.Branches.Presentation.Branches.TakeBackLastDay;

internal sealed class TakeBackLastDayEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/branches/{branchId}/last-day",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    BranchId branchId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(branchId), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
