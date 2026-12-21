using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.ListSessions;

internal sealed class ListSessionsHandler(
    IListSessionsQueryService sessions,
    ICurrentPrincipal caller,
    TimeProvider time
) : IQueryHandler<ListSessions, Result<OffsetPage<SessionItem>>>
{
    public async ValueTask<Result<OffsetPage<SessionItem>>> Handle(
        ListSessions query,
        CancellationToken cancellationToken
    ) => await sessions.ListAsync(caller.Subject(), caller.Session(), query.Page, time.GetUtcNow(), cancellationToken);
}
