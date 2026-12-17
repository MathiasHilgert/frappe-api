using Frappe.Geo.Application.Divisions.ListDivisions;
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
using Query = Frappe.Geo.Application.Divisions.ListDivisions.ListDivisions;

namespace Frappe.Geo.Presentation.Divisions.ListDivisions;

internal sealed class ListDivisionsEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/countries/{code}/divisions",
                async Task<Results<Ok<OffsetPage<DivisionSummary>>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    string? kind,
                    string? parent,
                    string? search,
                    int? page,
                    int? pageSize,
                    IQueryHandler<Query, Result<OffsetPage<DivisionSummary>>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var number = v.Query(OffsetRequest.Create(page, pageSize));
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var level = v.Field("kind", QueryText.Optional(kind, QueryText.Code));
                    var above = v.Field("parent", QueryText.Optional(parent, QueryText.Code));
                    var text = v.Field("search", QueryText.Optional(search, QueryText.Search));
                    var query = v.Build(() =>
                        new Query(
                            CountryCode.From(country),
                            level,
                            string.IsNullOrWhiteSpace(above) ? null : DivisionCode.From(above),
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
