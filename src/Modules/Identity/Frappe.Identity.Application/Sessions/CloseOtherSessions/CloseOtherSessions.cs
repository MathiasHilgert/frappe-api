using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.CloseOtherSessions;

/// <summary>Closes every session of the caller but the one that asks.</summary>
[Self, Audited(Kind = AuditKind.Session)]
internal sealed record CloseOtherSessions : ICommand<Result>;
