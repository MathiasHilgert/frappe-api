namespace Frappe.Geo.Application.Addresses;

internal static class AddressGaps
{
    /// <summary>What an outcome says to whoever asked, when it says anything.</summary>
    public static AddressGap? Of(AddressOutcome outcome) =>
        outcome switch
        {
            AddressOutcome.CapReached => AddressGap.CapReached,
            AddressOutcome.Unavailable => AddressGap.ProviderUnavailable,
            AddressOutcome.NotSupported => AddressGap.CountryNotSupported,
            _ => null,
        };
}
