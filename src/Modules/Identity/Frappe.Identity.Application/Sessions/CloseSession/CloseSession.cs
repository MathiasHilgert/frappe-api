using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.CloseSession;

/// <summary>Closes one session of the caller.</summary>
/// <param name="SessionId">Which one; <see langword="null"/> for the one that asks.</param>
[Self, Audited(Kind = AuditKind.Session)]
internal sealed record CloseSession(SessionId? SessionId) : ICommand<Result>;
