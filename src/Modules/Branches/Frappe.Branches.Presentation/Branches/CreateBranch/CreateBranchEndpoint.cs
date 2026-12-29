using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Branches.CreateBranch.CreateBranch;

namespace Frappe.Branches.Presentation.Branches.CreateBranch;

internal sealed class CreateBranchEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/branches",
                async Task<Results<Created<BranchResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    CreateBranchRequest request,
                    ICommandHandler<Command, Result<BranchResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(branch => $"/v1/businesses/{businessId}/branches/{branch.Id}");
                }
            )
            .RequireIdempotency();
}
