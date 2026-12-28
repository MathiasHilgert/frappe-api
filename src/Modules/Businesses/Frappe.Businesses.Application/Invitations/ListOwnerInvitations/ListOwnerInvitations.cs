using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.ListOwnerInvitations;

/// <summary>The invitations that wait for an answer. Only the primary owner sees them.</summary>
[Permission(BusinessPermissions.ViewInvitations)]
internal sealed record ListOwnerInvitations : IQuery<Result<OpenInvitations>>;
