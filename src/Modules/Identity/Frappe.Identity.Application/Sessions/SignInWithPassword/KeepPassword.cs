using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.SignInWithPassword;

/// <summary>
/// Makes sure the password that was checked is still the one of the subject, and keeps its hash as it is made today.
/// </summary>
/// <param name="SubjectId">Whose password it is.</param>
/// <param name="ChangedAt">From when the one that was checked was theirs.</param>
/// <param name="Renewed">Its hash as it is made today, when that one is older.</param>
[System]
internal sealed record KeepPassword(SubjectId SubjectId, DateTimeOffset ChangedAt, PasswordHash? Renewed)
    : ICommand<Result<SessionHolder>>;
