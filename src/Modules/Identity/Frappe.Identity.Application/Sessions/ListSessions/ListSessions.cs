using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.ListSessions;

/// <summary>Where the caller is signed in.</summary>
[Self]
internal sealed record ListSessions(OffsetRequest Page) : IQuery<Result<OffsetPage<SessionItem>>>;
