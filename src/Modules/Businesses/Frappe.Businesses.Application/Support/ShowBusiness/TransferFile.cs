namespace Frappe.Businesses.Application.Support.ShowBusiness;

internal sealed record TransferFile(
    Guid FromPersonId,
    Guid ToPersonId,
    DateTimeOffset OfferedAt,
    DateTimeOffset TransferredAt,
    DateTimeOffset? UndoneAt
);
