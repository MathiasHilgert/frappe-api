using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Sessions.ProveWithPassword;

internal sealed record OwnPassword(Email Email, PasswordHash Hash, DateTimeOffset ChangedAt);
