using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Legal.AcceptLegalDocument.AcceptLegalDocument;

namespace Frappe.Identity.Presentation.Legal.AcceptLegalDocument;

internal sealed class AcceptLegalDocumentEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/me/legal-acceptances",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    AcceptLegalDocumentRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict),
                ProblemBody.Response(StatusCodes.Status422UnprocessableEntity)
            );
}
