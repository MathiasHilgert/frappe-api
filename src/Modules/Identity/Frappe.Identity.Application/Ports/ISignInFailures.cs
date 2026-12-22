using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// How many times one place fails to sign in with one address. It never counts an address alone: whoever knows the
/// one of Ana could keep her out.
/// </summary>
internal interface ISignInFailures
{
    /// <summary>
    /// Counts a try before it is checked, or says how long until the next one. Whoever sends many at once gets no
    /// more tries than whoever sends them one by one.
    /// </summary>
    Task<TimeSpan?> CountAsync(Email address, Origin origin, CancellationToken cancellationToken);

    /// <summary>They got it right: what they failed before no longer counts.</summary>
    Task ForgetAsync(Email address, Origin origin, CancellationToken cancellationToken);
}
