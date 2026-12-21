using Frappe.Identity.Application.Sessions.ListSessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Identity.Application.Sessions.ListSessions.ListSessions;

namespace Frappe.Identity.Presentation.Sessions.ListSessions;

internal sealed class ListSessionsEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/me/sessions",
            async Task<Results<Ok<OffsetPage<SessionItem>>, ValidationProblem, ProblemHttpResult>> (
                int? page,
                int? pageSize,
                IQueryHandler<Query, Result<OffsetPage<SessionItem>>> handler,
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
