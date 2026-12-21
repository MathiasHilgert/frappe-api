using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// How many codes an address is sent, whatever they are for and whoever asks: nobody fills the mailbox of somebody
/// else. It counts addresses, with an account or without one, so it tells nothing of them.
/// </summary>
internal interface ICodeAllowance
{
    /// <summary>Takes one, or says how long until there is one.</summary>
    Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken);
}
