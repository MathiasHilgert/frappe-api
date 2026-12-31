namespace Frappe.Branches.Domain.Places;

/// <summary>An address to keep. Each piece was read by <see cref="AddressLine"/>.</summary>
internal sealed record AddressDraft(
    string Street,
    string Number,
    string? PostalCode,
    string? Unit,
    string? Floor,
    string? InsideOf,
    MapPoint? Point,
    AddressSource FoundBy
)
{
    // It holds what an address does.
    public override string ToString() => "***";
}
