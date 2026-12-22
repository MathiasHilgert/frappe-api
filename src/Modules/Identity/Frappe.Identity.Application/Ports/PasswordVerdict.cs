using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>What comes out of checking a password.</summary>
/// <param name="IsRight">Whether it is the one.</param>
/// <param name="Renewed">Its hash as it is made today, when the one kept was made in an older way.</param>
internal readonly record struct PasswordVerdict(bool IsRight, PasswordHash? Renewed = null);
