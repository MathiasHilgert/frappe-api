using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.RefuseLink;

/// <summary>
/// Whoever has the link says no, without an account. Their request is of nobody, so it does not enter the business: it
/// leaves word, and the business ends the invitation and tells its primary owner when it settles.
/// </summary>
[Public]
internal sealed record RefuseLink(InvitationToken Token) : ICommand<Result>;
