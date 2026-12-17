namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Turns a credential into a principal. The platform assumes no token format and no identity provider: an
/// identity module registers one authenticator per scheme it accepts.
/// </summary>
public interface IAuthenticator
{
    /// <summary>The scheme this authenticator accepts, compared without case.</summary>
    string Scheme { get; }

    /// <summary>
    /// The session behind the credential, or <see langword="null"/> when the credential is not valid. The tenant
    /// of the returned principal, when it has one, is the tenant the session is pinned to.
    /// </summary>
    ValueTask<ICurrentPrincipal?> AuthenticateAsync(Credential credential, CancellationToken cancellationToken);
}
