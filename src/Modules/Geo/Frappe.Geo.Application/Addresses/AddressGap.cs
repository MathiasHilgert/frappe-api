namespace Frappe.Geo.Application.Addresses;

/// <summary>
/// Why an answer came with no address. None of them is an error: the form keeps working and the address can be typed.
/// </summary>
internal enum AddressGap
{
    /// <summary>The platform reached what it may ask in a day.</summary>
    CapReached,

    /// <summary>No provider could be reached.</summary>
    ProviderUnavailable,

    /// <summary>The country has no address provider.</summary>
    CountryNotSupported,

    /// <summary>The provider no longer knows the suggestion.</summary>
    SuggestionUnknown,
}
