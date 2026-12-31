using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Branches.RelocateBranch.RelocateBranch;

namespace Frappe.Branches.Presentation.Branches.RelocateBranch;

internal sealed class RelocateBranchEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/branches/{branchId}/relocation",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    BranchId branchId,
                    AddressRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var address = request.Read();
                    if (address.IsFailure)
                        return address.ToValidationProblem();

                    var (at, locality, confirms) = address.Value;
                    var result = await handler.Handle(new Command(branchId, at, locality, confirms), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
