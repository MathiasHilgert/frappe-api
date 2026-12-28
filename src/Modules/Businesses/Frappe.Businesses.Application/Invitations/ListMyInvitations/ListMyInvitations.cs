using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.ListMyInvitations;

/// <summary>The invitations that wait for whoever is signed in, the newest first.</summary>
[Self]
internal sealed record ListMyInvitations(PageRequest Page) : IQuery<Result<CursorPage<MyInvitation>>>;
