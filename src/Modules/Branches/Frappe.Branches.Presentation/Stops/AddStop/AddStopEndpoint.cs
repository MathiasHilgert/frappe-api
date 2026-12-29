using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Stops.AddStop.AddStop;

namespace Frappe.Branches.Presentation.Stops.AddStop;

internal sealed class AddStopEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/branches/{branchId}/stops",
                async Task<Results<Created<ShownStop>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    BranchId branchId,
                    StopRequest request,
                    ICommandHandler<Command, Result<ShownStop>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var stop = request.Read(StopId.New());
                    if (stop.IsFailure)
                        return stop.ToValidationProblem();

                    var result = await handler.Handle(
                        new Command(branchId, stop.Value, request.ConfirmsDistance),
                        cancellationToken
                    );
                    return result.ToCreated(stop =>
                        $"/v1/businesses/{businessId}/branches/{branchId.Value}/stops/{stop.Id}"
                    );
                }
            )
            .RequireIdempotency()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
