using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Businesses.CreateBusiness.CreateBusiness;

namespace Frappe.Businesses.Presentation.Businesses.CreateBusiness;

/// <summary>The work is of the business that is being born, so it runs inside of it before it exists.</summary>
internal sealed class CreateBusinessEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/businesses",
                async Task<Results<Created<BusinessResponse>, ValidationProblem, ProblemHttpResult>> (
                    CreateBusinessRequest request,
                    HttpResponse response,
                    ICurrentLocale current,
                    ICommandHandler<Command, Result<BusinessResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    if (result.IsSuccess)
                        response.Headers.ContentLanguage = current.Reader.Value;

                    return result.ToCreated(business => $"/v1/businesses/{business.Id}");
                }
            )
            .RequireIdempotency()
            .WorksInFoundTenant(
                (ICreationRepository creations, TenantClue clue, CancellationToken token) =>
                    creations.FindOrNewAsync(new(clue.Caller), clue.Key!, token)
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
