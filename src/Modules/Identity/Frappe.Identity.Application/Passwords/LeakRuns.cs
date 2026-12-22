using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Identity.Application.Passwords;

internal static class LeakRuns
{
    /// <summary>
    /// Whether the password is in a known leak, asked once however often the request runs: the service may answer the
    /// second time what it could not the first, and by then the password may be the one of the account.
    /// </summary>
    public static ValueTask<bool> IsLeakedAsync(
        this IOncePerRun once,
        ILeakedPasswords leaked,
        NewPassword password,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(once);
        return once.RunAsync(
            nameof(IsLeakedAsync),
            async token => await leaked.HasAsync(password, token),
            cancellationToken
        );
    }
}
