using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.Infrastructure.Sessions;

/// <summary>
/// Ten in fifteen minutes, counted once for every replica. When the store of the counts does not answer nobody is
/// stopped here: the limit of each caller still holds.
/// </summary>
internal sealed class SignInFailures(ISharedWindows windows, IPersonalLookup lookup) : ISignInFailures
{
    private static readonly SharedWindow[] Windows = [new(Limit: 10, TimeSpan.FromMinutes(15), Slides: true)];

    public async Task<TimeSpan?> CountAsync(Email address, Origin origin, CancellationToken cancellationToken)
    {
        var answer = await windows.TakeAsync(Name(address, origin), Windows, cancellationToken);
        return answer is { IsTaken: false } refused ? refused.RetryAfter : null;
    }

    public Task ForgetAsync(Email address, Origin origin, CancellationToken cancellationToken) =>
        windows.ForgetAsync(Name(address, origin), Windows, cancellationToken).AsTask();

    // The store is not where personal data is kept: it gets a hash that only the platform can make.
    private string Name(Email address, Origin origin)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(origin);
        return $"identity:sign-in:{Convert.ToHexString(lookup.HashInNoTenant($"{address.Value} {origin.Value}"))}";
    }
}
