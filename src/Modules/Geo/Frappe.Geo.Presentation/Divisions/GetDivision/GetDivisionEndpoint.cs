using Frappe.Geo.Application.Divisions.GetDivision;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Divisions.GetDivision.GetDivision;

namespace Frappe.Geo.Presentation.Divisions.GetDivision;

internal sealed class GetDivisionEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/countries/{code}/divisions/{division}",
                async Task<Results<Ok<DivisionDetails>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    string division,
                    IQueryHandler<Query, Result<DivisionDetails>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var wanted = v.Field("division", QueryText.Of(division, QueryText.Code));
                    var query = v.Build(() => new Query(CountryCode.From(country), DivisionCode.From(wanted)));
                    if (query.IsFailure)
                        return query.ToValidationProblem();

                    var result = await handler.Handle(query.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
