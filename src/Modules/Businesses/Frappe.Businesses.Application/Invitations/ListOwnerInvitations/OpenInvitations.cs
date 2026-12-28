namespace Frappe.Businesses.Application.Invitations.ListOwnerInvitations;

/// <summary>The invitations of a business that wait for an answer.</summary>
/// <param name="Items">All of them, the ones that expire first first. With the owners there are ten at most.</param>
internal sealed record OpenInvitations(IReadOnlyList<OpenInvitation> Items);
