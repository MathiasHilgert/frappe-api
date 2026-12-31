using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Schedules.LoadDate.LoadDate;

namespace Frappe.Branches.Presentation.Schedules.LoadDate;

internal sealed class LoadDateEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/branch-special-dates",
                async Task<Results<Ok<GroupResponse>, ValidationProblem, ProblemHttpResult>> (
                    DateOfBranchesRequest request,
                    ICommandHandler<Command, Result<GroupResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .RequireIdempotency();
}
