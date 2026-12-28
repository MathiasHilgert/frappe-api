using Frappe.Businesses.Application.Types.ListBusinessTypes;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Types.ListBusinessTypes.ListBusinessTypes;

namespace Frappe.Businesses.Presentation.Types.ListBusinessTypes;

internal sealed class ListBusinessTypesEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/business-types",
            async Task<Results<Ok<OffsetPage<BusinessTypeSummary>>, ValidationProblem, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                HttpResponse response,
                ICurrentLocale current,
                IQueryHandler<Query, Result<OffsetPage<BusinessTypeSummary>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                var number = v.Query(OffsetRequest.Create(page, pageSize));
                var query = v.Build(() => new Query(number));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );
}
