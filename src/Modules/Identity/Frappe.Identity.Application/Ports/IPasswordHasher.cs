using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>Slow and hungry on purpose: whoever steals the hashes pays that for every password they try.</summary>
internal interface IPasswordHasher
{
    Task<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken);

    /// <summary>
    /// Whether it is the password of that hash. With no hash the answer is no, and it takes as long: the time does
    /// not tell that an address has no account.
    /// </summary>
    Task<PasswordVerdict> VerifyAsync(PasswordHash? hash, TypedPassword typed, CancellationToken cancellationToken);
}
