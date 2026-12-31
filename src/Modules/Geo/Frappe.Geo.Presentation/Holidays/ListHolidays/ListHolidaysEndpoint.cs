using System.ComponentModel.DataAnnotations;
using Frappe.Geo.Application.Holidays.ListHolidays;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Holidays.ListHolidays.ListHolidays;

namespace Frappe.Geo.Presentation.Holidays.ListHolidays;

internal sealed class ListHolidaysEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/countries/{code}/holidays",
                async Task<Results<Ok<HolidayList>, ValidationProblem, ProblemHttpResult>> (
                    string code,
                    [Required] string? from,
                    [Required] string? to,
                    string? division,
                    string? locality,
                    HttpResponse response,
                    ICurrentLocale current,
                    IQueryHandler<Query, Result<HolidayList>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var country = v.Field("code", QueryText.Of(code, QueryText.Code));
                    var place = v.Field("division", QueryText.Optional(division, QueryText.Code));
                    var town = v.Field("locality", QueryText.Optional(locality, QueryText.Code));
                    var first = v.Field("from", QueryDate.Of(from));
                    var last = v.Field("to", QueryDate.Of(to));
                    var query = v.Build(() =>
                        Query.Create(
                            CountryCode.From(country),
                            string.IsNullOrWhiteSpace(place) ? null : DivisionCode.From(place),
                            string.IsNullOrWhiteSpace(town) ? null : LocalityCode.From(town),
                            first,
                            last
                        )
                    );
                    if (query.IsFailure)
                        return query.ToValidationProblem();

                    if (query.Value.IsFailure)
                        return query.Value.ToValidationProblem();

                    var result = await handler.Handle(query.Value.Value, cancellationToken);
                    if (result.IsSuccess)
                        response.Headers.ContentLanguage = current.Reader.Value;

                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
