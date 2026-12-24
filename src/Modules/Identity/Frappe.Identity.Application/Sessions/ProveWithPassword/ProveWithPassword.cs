using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.ProveWithPassword;

/// <summary>Whoever is signed in proves again that it is them, before something delicate.</summary>
/// <param name="Password">What proves it.</param>
/// <param name="Origin">Where the request comes from. Failures are counted by it for a while.</param>
[Self, Audited(Kind = AuditKind.Session)]
internal sealed record ProveWithPassword(TypedPassword Password, Origin Origin) : ICommand<Result>;
