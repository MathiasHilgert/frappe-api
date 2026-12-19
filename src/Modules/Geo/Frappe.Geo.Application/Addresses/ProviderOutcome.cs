namespace Frappe.Geo.Application.Addresses;

/// <summary>How a call to an address provider ended.</summary>
internal enum ProviderOutcome
{
    /// <summary>It answered.</summary>
    Answered,

    /// <summary>It could not be reached, or answered what could not be read.</summary>
    Unavailable,

    /// <summary>It answered that it does not know the suggestion.</summary>
    Unknown,
}
