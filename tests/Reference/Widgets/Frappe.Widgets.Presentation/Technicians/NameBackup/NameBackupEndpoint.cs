using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Technicians.NameBackup.NameBackup;

namespace Frappe.Widgets.Presentation.Technicians.NameBackup;

internal sealed class NameBackupEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut(
                "/technicians/me/backup",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    TechnicianEmailRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var email = request.ToEmail();
                    if (email.IsFailure)
                        return email.ToValidationProblem();

                    var result = await handler.Handle(new Command(email.Value), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithIfMatch()
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status403Forbidden),
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict)
            );
}
