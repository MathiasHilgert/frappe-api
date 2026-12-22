using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>Slow and hungry on purpose: whoever steals the hashes pays that for every password they try.</summary>
internal interface IPasswordHasher
{
    Task<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken);
}
