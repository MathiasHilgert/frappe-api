using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions.Paging;

namespace Frappe.Identity.Application.Sessions.ListSessions;

internal interface IListSessionsQueryService
{
    /// <summary>The sessions of the subject that still count, the last used first.</summary>
    Task<OffsetPage<SessionItem>> ListAsync(
        SubjectId subject,
        SessionId current,
        OffsetRequest page,
        DateTimeOffset now,
        CancellationToken cancellationToken
    );
}
