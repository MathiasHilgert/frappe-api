using System.Globalization;
using Frappe.Branches.Application.Schedules.GetOpening;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Branches.Application.Schedules.GetOpening.GetOpening;

namespace Frappe.Branches.Presentation.Schedules.GetOpening;

internal sealed class GetOpeningEndpoint : IEndpoint
{
    private const string Format = "yyyy-MM-dd'T'HH:mm";

    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/branches/{branchId}/opening",
            async Task<Results<Ok<OpeningResponse>, ValidationProblem, ProblemHttpResult>> (
                BranchId branchId,
                string? at,
                HttpResponse response,
                ICurrentLocale current,
                IQueryHandler<Query, Result<OpeningResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                DateTime? clock = at is null ? null : v.Field("at", Read(at));
                var query = v.Build(() => new Query(branchId, clock));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );

    /// <summary>What a clock on the wall of the branch shows: it has no zone, since the branch has one.</summary>
    private static Result<DateTime> Read(string at) =>
        DateTime.TryParseExact(at, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock)
        && string.Equals(clock.ToString(Format, CultureInfo.InvariantCulture), at, StringComparison.Ordinal)
            ? clock
            : OpeningReach.InvalidMoment;
}
