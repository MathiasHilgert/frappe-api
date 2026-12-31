using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Schedules.ClearPeriod.ClearPeriod;

namespace Frappe.Branches.Presentation.Schedules.ClearPeriod;

internal sealed class ClearPeriodEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/branches/{branchId}/periods/{periodId}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    BranchId branchId,
                    PeriodId periodId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(branchId, periodId), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
