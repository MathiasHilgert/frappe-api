using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>
/// How many invitations somebody sends to one address, whatever the business: nobody fills the mailbox of somebody else.
/// It counts what each person sends apart, so nobody learns that others invited them too.
/// </summary>
internal interface IInvitationAllowance
{
    /// <summary>Takes one, or says how long until there is one.</summary>
    Task<TimeSpan?> TakeAsync(PersonId by, InvitedEmail email, CancellationToken cancellationToken);
}
