using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Identity.Application.Passwords;

/// <summary>
/// A password that somebody chooses, before it is of any account: whether it may be used, and what is kept of it. Each is asked
/// once however often the platform runs the request.
/// </summary>
internal sealed class ChosenPasswords(ILeakedPasswords leaked, IPasswordHasher hasher, IOncePerRun once)
{
    /// <summary>
    /// Whether it is in a known leak. The service may answer the second time what it could not the first, and by then the
    /// password may be the one of the account.
    /// </summary>
    public ValueTask<bool> IsLeakedAsync(NewPassword password, CancellationToken cancellationToken) =>
        once.RunAsync(nameof(IsLeakedAsync), async token => await leaked.HasAsync(password, token), cancellationToken);

    /// <summary>Takes its time. With the same hash, a second run knows that the password it finds is the one it set.</summary>
    public ValueTask<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken) =>
        once.RunAsync(nameof(PasswordHash), async token => await hasher.HashAsync(password, token), cancellationToken);
}
