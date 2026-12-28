using Frappe.Businesses.Application.Invitations.ListMyInvitations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Invitations.ListMyInvitations.ListMyInvitations;

namespace Frappe.Businesses.Presentation.Invitations.ListMyInvitations;

internal sealed class ListMyInvitationsEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/me/owner-invitations",
                async Task<Results<Ok<CursorPage<MyInvitation>>, ValidationProblem, ProblemHttpResult>> (
                    int? limit,
                    string? cursor,
                    HttpResponse response,
                    ICurrentLocale current,
                    IQueryHandler<Query, Result<CursorPage<MyInvitation>>> handler,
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
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
