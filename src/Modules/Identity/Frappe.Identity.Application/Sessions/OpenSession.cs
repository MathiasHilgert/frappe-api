using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions;

/// <summary>Opens a session for a subject that has just proved who it is. Every sign-in method ends here.</summary>
[System]
internal sealed record OpenSession(SubjectId SubjectId, SignInMethod Method, DeviceName? Device)
    : ICommand<Result<SessionResponse>>;
