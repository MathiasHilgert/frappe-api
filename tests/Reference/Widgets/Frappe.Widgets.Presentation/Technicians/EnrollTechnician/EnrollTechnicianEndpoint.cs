using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Technicians.EnrollTechnician.EnrollTechnician;

namespace Frappe.Widgets.Presentation.Technicians.EnrollTechnician;

internal sealed class EnrollTechnicianEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/technicians",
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
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
