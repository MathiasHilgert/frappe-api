using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Localities.ListLocalities.ListLocalities;

namespace Frappe.Geo.Presentation.Localities.ListLocalities;

internal sealed class ListLocalitiesEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/countries/{code}/localities",
                async Task<Results<Ok<OffsetPage<LocalitySummary>>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    string? division,
                    string? search,
                    int? page,
                    int? pageSize,
                    IQueryHandler<Query, Result<OffsetPage<LocalitySummary>>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var number = v.Query(OffsetRequest.Create(page, pageSize));
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var within = v.Field("division", QueryText.Optional(division, QueryText.Code));
                    var text = v.Field("search", QueryText.Optional(search, QueryText.Search));
                    var query = v.Build(() =>
                        new Query(
                            CountryCode.From(country),
                            string.IsNullOrWhiteSpace(within) ? null : DivisionCode.From(within),
                            text,
                            number
                        )
                    );
                    if (query.IsFailure)
                        return query.ToValidationProblem();

                    var result = await handler.Handle(query.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
