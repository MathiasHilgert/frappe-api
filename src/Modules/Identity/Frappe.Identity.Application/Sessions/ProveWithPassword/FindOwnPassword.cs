using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.ProveWithPassword;

/// <summary>Reads what is kept of the password of a subject; none when it signs in another way.</summary>
[System]
internal sealed record FindOwnPassword(SubjectId SubjectId) : ICommand<Result<OwnPassword?>>;
