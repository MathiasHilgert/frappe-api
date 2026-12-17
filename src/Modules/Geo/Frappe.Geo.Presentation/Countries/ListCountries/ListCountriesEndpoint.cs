using Frappe.Geo.Application.Countries.ListCountries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Countries.ListCountries.ListCountries;

namespace Frappe.Geo.Presentation.Countries.ListCountries;

internal sealed class ListCountriesEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/countries",
            async Task<Results<Ok<OffsetPage<CountrySummary>>, ValidationProblem, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                IQueryHandler<Query, Result<OffsetPage<CountrySummary>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                var number = v.Query(OffsetRequest.Create(page, pageSize));
                var query = v.Build(() => new Query(number));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                return result.ToOk();
            }
        );
}
