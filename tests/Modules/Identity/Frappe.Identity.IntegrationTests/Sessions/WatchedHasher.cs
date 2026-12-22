using System.Collections.Concurrent;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>The real hashes. A test says what happens in the world while a password is being checked.</summary>
internal sealed class WatchedHasher(IPasswordHasher real, ConcurrentDictionary<string, Func<Task>> during)
    : IPasswordHasher
{
    public Task<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken) =>
        real.HashAsync(password, cancellationToken);

    public async Task<PasswordVerdict> VerifyAsync(
        PasswordHash? hash,
        TypedPassword typed,
        CancellationToken cancellationToken
    )
    {
        var verdict = await real.VerifyAsync(hash, typed, cancellationToken);
        if (hash is not null && during.TryRemove(hash.Value, out var happens))
            await happens();

        return verdict;
    }
}
