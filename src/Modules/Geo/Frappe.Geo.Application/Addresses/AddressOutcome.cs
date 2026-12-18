namespace Frappe.Geo.Application.Addresses;

/// <summary>How a request for addresses ended, for the metric.</summary>
internal enum AddressOutcome
{
    /// <summary>A provider answered with something.</summary>
    Answered,

    /// <summary>A provider answered that it knows nothing like it.</summary>
    Empty,

    /// <summary>Every provider that could answer had reached its cap of the day.</summary>
    CapReached,

    /// <summary>No provider could be reached.</summary>
    Unavailable,

    /// <summary>The country has no address provider.</summary>
    NotSupported,
}
