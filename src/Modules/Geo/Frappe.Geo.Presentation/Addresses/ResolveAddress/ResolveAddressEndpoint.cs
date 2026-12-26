using Frappe.Geo.Application.Addresses.ResolveAddress;
using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Geo.Application.Addresses.ResolveAddress.ResolveAddress;

namespace Frappe.Geo.Presentation.Addresses.ResolveAddress;

/// <summary>
/// It hangs from the country, as everything of a country does. A POST, so an address is never part of a URL: URLs end up in access logs and traces. It is limited per origin more
/// tightly than the rest of the API, because each request may cost a call to a provider.
/// </summary>
internal sealed class ResolveAddressEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/countries/{code}/address-resolutions",
                async Task<Results<Ok<AddressResolution>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    ResolveAddressRequest request,
                    ICommandHandler<Command, Result<AddressResolution>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var suggestion = v.Field("suggestion", SuggestionId.Create(request.Suggestion));
                    var command = v.Build(() => new Command(CountryCode.From(country), suggestion));
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Metered)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
