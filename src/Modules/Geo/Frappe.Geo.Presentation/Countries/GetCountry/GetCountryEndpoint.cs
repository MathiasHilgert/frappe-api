using Frappe.Geo.Application.Countries.GetCountry;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Countries.GetCountry.GetCountry;

namespace Frappe.Geo.Presentation.Countries.GetCountry;

internal sealed class GetCountryEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/countries/{code}",
                async Task<Results<Ok<CountryDetails>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    IQueryHandler<Query, Result<CountryDetails>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var query = v.Build(() => new Query(CountryCode.From(country)));
                    if (query.IsFailure)
                        return query.ToValidationProblem();

                    var result = await handler.Handle(query.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
