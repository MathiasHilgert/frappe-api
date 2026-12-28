using Frappe.Businesses.Application.Businesses.ListBusinesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Businesses.ListBusinesses.ListBusinesses;

namespace Frappe.Businesses.Presentation.Businesses.ListBusinesses;

internal sealed class ListBusinessesEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/businesses",
            async Task<Results<Ok<CursorPage<BusinessSummary>>, ValidationProblem, ProblemHttpResult>> (
                int? limit,
                string? cursor,
                HttpResponse response,
                ICurrentLocale current,
                IQueryHandler<Query, Result<CursorPage<BusinessSummary>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                var page = v.Query(PageRequest.Create(limit, cursor));
                var query = v.Build(() => new Query(page));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );
}
