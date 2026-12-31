namespace Frappe.Branches.Domain.Places;

/// <summary>How an address was found.</summary>
internal enum AddressSource
{
    /// <summary>It was chosen among those of the search.</summary>
    Search = 0,

    /// <summary>Somebody wrote it.</summary>
    ByHand = 1,
}
