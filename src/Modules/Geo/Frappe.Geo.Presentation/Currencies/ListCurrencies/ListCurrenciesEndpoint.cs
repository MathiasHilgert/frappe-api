using Frappe.Geo.Application.Currencies.ListCurrencies;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Currencies.ListCurrencies.ListCurrencies;

namespace Frappe.Geo.Presentation.Currencies.ListCurrencies;

internal sealed class ListCurrenciesEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/currencies",
            async Task<Results<Ok<OffsetPage<CurrencySummary>>, ValidationProblem, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                IQueryHandler<Query, Result<OffsetPage<CurrencySummary>>> handler,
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
