namespace Frappe.Geo.Application.Addresses;

/// <summary>
/// Why an answer came with no address. None of them is an error: the form keeps working and the address can be typed.
/// </summary>
internal static class AddressGaps
{
    /// <summary>The platform reached what it may ask in a day.</summary>
    public const string CapReached = "cap_reached";

    /// <summary>No provider could be reached.</summary>
    public const string ProviderUnavailable = "provider_unavailable";

    /// <summary>The country has no address provider.</summary>
    public const string CountryNotSupported = "country_not_supported";

    /// <summary>The provider no longer knows the suggestion.</summary>
    public const string SuggestionUnknown = "suggestion_unknown";

    public static string? Of(AddressOutcome outcome) =>
        outcome switch
        {
            AddressOutcome.CapReached => CapReached,
            AddressOutcome.Unavailable => ProviderUnavailable,
            AddressOutcome.NotSupported => CountryNotSupported,
            _ => null,
        };
}
