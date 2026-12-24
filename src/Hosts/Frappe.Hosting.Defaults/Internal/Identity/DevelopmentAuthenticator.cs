using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal.Identity;

/// <summary>
/// Believes whoever the caller says it is. It exists so a business can be tried without signing in, and only where
/// <see cref="DevelopmentOptions.Authentication"/> is on. The person it makes up has no account: the routes below
/// <c>/v1/me</c> need a real session.
/// </summary>
internal sealed class DevelopmentAuthenticator(IOptions<DevelopmentOptions> options, TimeProvider time) : IAuthenticator
{
    public string Scheme => DevelopmentOptions.Scheme;

    public ValueTask<ICurrentPrincipal?> AuthenticateAsync(Credential credential, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credential);
        if (!options.Value.Authentication)
            return ValueTask.FromResult<ICurrentPrincipal?>(null);

        // "alice" is a session pinned to no tenant; "alice@<tenant id>" is pinned to that tenant.
        var parts = credential.Value.Split('@', 2);
        if (parts[0].Length == 0)
            return ValueTask.FromResult<ICurrentPrincipal?>(null);

        TenantId? pinned = null;
        if (parts.Length == 2)
        {
            if (!Guid.TryParse(parts[1], out var tenant))
                return ValueTask.FromResult<ICurrentPrincipal?>(null);

            pinned = new TenantId(tenant);
        }

        return ValueTask.FromResult<ICurrentPrincipal?>(
            new SessionPrincipal(PrincipalKind.User, parts[0], pinned)
            {
                Actor = Actor.Person(parts[0], parts[0]),
                SessionId = parts[0],
                ProvenAt = time.GetUtcNow(),
            }
        );
    }
}
