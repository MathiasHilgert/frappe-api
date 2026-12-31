using System.Globalization;
using Frappe.Branches.Application.Holidays.ListBranchHolidays;
using Frappe.Branches.Domain.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Branches.Application.Holidays.ListBranchHolidays.ListBranchHolidays;

namespace Frappe.Branches.Presentation.Holidays.ListBranchHolidays;

internal sealed class ListBranchHolidaysEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/branch-holidays",
            async Task<Results<Ok<BranchHolidaysResponse>, ValidationProblem, ProblemHttpResult>> (
                string? until,
                IQueryHandler<Query, Result<BranchHolidaysResponse>> handler,
                ICurrentLocale current,
                HttpResponse response,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                DateOnly? last = until is null ? null : v.Field("until", Read(until));
                var query = v.Build(() => new Query(last));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );

    private static Result<DateOnly> Read(string until) =>
        DateOnly.TryParseExact(until, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : HolidayErrors.Until;
}
