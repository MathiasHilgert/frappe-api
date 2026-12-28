namespace Frappe.Businesses.Application.Transfers;

/// <summary>An offer that waits for an answer.</summary>
/// <param name="PersonId">The owner the business is offered to.</param>
/// <param name="ExpiresAt">Until when they may accept.</param>
internal sealed record OwnershipTransferResponse(Guid PersonId, DateTimeOffset ExpiresAt);
