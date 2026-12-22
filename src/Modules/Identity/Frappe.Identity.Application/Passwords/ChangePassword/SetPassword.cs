using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

/// <summary>Changes the password and says from when no other session counts.</summary>
/// <param name="SubjectId">Whose password it is.</param>
/// <param name="SessionId">The session that asks for it. It may have ended since the request began.</param>
/// <param name="Hash">What is kept of the password.</param>
[System]
internal sealed record SetPassword(SubjectId SubjectId, SessionId SessionId, PasswordHash Hash)
    : ICommand<Result<DateTimeOffset>>;
