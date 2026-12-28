using Frappe.Platform.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using ValidationProblem = Frappe.Platform.Http.ValidationProblem;

namespace Frappe.Widgets.IntegrationTests.Workshops;

/// <summary>A route of no business whose work belongs to one, as creating a business or accepting an invitation to it.</summary>
internal sealed class OpenWorkshopEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/workshops/{workshopId:guid}",
                async Task<Results<Created<WidgetId>, ValidationProblem, ProblemHttpResult>> (
                    OpenWorkshopRequest request,
                    ICommandHandler<OpenWorkshop, Result<WidgetId>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = new OpenWorkshop(
                        WidgetName.Create(request.Name).Value,
                        ContactEmail.Create(request.Contact).Value
                    );
                    return (await handler.Handle(command, cancellationToken)).ToCreated(id =>
                        $"/v1/widgets/{id.Value}"
                    );
                }
            )
            .RequireIdempotency()
            .WorksInFoundTenant(
                (IWorkshops workshops, TenantClue clue, CancellationToken token) =>
                    workshops.TenantOfAsync(clue.Id("workshopId"), clue.Caller, clue.Key, token)
            )
            .ExcludeFromDescription();
}
