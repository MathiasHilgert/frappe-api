using Frappe.Geo.Application.Languages.ListLanguages;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Geo.Application.Languages.ListLanguages.ListLanguages;

namespace Frappe.Geo.Presentation.Languages.ListLanguages;

internal sealed class ListLanguagesEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/languages",
            async Task<Results<Ok<OffsetPage<LanguageSummary>>, ValidationProblem, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                IQueryHandler<Query, Result<OffsetPage<LanguageSummary>>> handler,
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
