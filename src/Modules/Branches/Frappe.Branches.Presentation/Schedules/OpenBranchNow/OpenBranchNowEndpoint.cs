using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Schedules.OpenBranchNow.OpenBranchNow;

namespace Frappe.Branches.Presentation.Schedules.OpenBranchNow;

internal sealed class OpenBranchNowEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/branches/{branchId}/extra-openings",
                async Task<Results<Created<LiveChangeResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    BranchId branchId,
                    ExtraOpeningRequest request,
                    ICommandHandler<Command, Result<LiveChangeResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand(branchId);
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(change =>
                        $"/v1/businesses/{businessId}/branches/{branchId.Value}/extra-openings/{change.Id}"
                    );
                }
            )
            .RequireIdempotency()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
