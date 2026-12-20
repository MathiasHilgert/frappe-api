namespace Frappe.Geo.Application.Addresses;

/// <summary>What is asked of an address provider. Each one is counted, and capped, on its own.</summary>
internal enum AddressOperation
{
    /// <summary>Suggestions for a text someone is typing.</summary>
    Suggest,

    /// <summary>The address behind a suggestion someone chose.</summary>
    Resolve,
}
