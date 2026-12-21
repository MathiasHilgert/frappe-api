using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions;

/// <summary>Whoever holds the session has just proved again who they are.</summary>
[System]
internal sealed record ProveSession(SubjectId SubjectId, SessionId SessionId, DateTimeOffset At) : ICommand<Result>;
