using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// How many codes in a row are wrong for an address, whatever they are for and whoever tries. Each code stands a few
/// tries; without this, somebody who asks for one after another for a year would guess one. It counts addresses, with
/// an account or without one, so it tells nothing of them.
/// </summary>
internal interface ICodeFailures
{
    /// <summary>Counts a try before it is checked, or says how long until the next one.</summary>
    Task<TimeSpan?> CountAsync(Email address, CancellationToken cancellationToken);

    /// <summary>
    /// How long until another try, without counting one. <see langword="null"/> when there is one now. A code nobody
    /// could use is not worth a mail.
    /// </summary>
    Task<TimeSpan?> WaitAsync(Email address, CancellationToken cancellationToken);

    /// <summary>They got it right: what failed before no longer counts.</summary>
    Task ForgetAsync(Email address, CancellationToken cancellationToken);
}
