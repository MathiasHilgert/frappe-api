namespace Frappe.Businesses.Application.Support.ShowBusiness;

internal sealed record OwnerFile(Guid PersonId, bool IsPrimary, DateTimeOffset Since, DateTimeOffset? InvitedAt);
