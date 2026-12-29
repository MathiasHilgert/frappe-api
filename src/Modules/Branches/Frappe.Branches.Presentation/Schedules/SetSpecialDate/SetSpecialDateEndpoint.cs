using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Schedules.SetSpecialDate.SetSpecialDate;

namespace Frappe.Branches.Presentation.Schedules.SetSpecialDate;

internal sealed class SetSpecialDateEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut(
                "/branches/{branchId}/special-dates/{date}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    BranchId branchId,
                    DateOnly date,
                    SpecialDateRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var asked = request.Read(date);
                    if (asked.IsFailure)
                        return asked.ToValidationProblem();

                    var result = await handler.Handle(new Command(branchId, asked.Value), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
