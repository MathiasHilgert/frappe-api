using Frappe.Businesses.Application.Invitations;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>Reads an invitation from outside of its business, which is where whoever has one is.</summary>
internal interface IInvitationReader
{
    /// <summary>It is there also when it is over: the mail that says so still names who it was for.</summary>
    Task<StoredInvitation?> FindAsync(OwnerInvitationId id, CancellationToken cancellationToken);
}
