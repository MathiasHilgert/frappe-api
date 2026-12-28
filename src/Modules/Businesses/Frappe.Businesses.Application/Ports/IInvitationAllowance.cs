using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>
/// How many invitations somebody sends, to one address and in all, whatever the business: no account fills the mailbox of
/// somebody else, nor writes to strangers all day. It counts what each person sends apart, so nobody learns that others
/// invited them too; many accounts together are not counted as one.
/// </summary>
internal interface IInvitationAllowance
{
    /// <summary>Takes one, or says how long until there is one.</summary>
    Task<TimeSpan?> TakeAsync(PersonId by, InvitedEmail email, CancellationToken cancellationToken);
}
