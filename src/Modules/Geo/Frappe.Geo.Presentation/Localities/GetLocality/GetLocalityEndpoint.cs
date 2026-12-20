using Frappe.Geo.Application.Localities.GetLocality;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Localities.GetLocality.GetLocality;

namespace Frappe.Geo.Presentation.Localities.GetLocality;

internal sealed class GetLocalityEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/countries/{code}/localities/{locality}",
                async Task<Results<Ok<LocalityDetails>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    string locality,
                    IQueryHandler<Query, Result<LocalityDetails>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var wanted = v.Field("locality", QueryText.Of(locality, QueryText.Code));
                    var query = v.Build(() => new Query(CountryCode.From(country), LocalityCode.From(wanted)));
                    if (query.IsFailure)
                        return query.ToValidationProblem();

                    var result = await handler.Handle(query.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
