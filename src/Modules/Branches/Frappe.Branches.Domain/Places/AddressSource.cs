namespace Frappe.Branches.Domain.Places;

/// <summary>
/// How an address was found. Each one has a bit of its own, so two that are written at once are none of them.
/// </summary>
internal enum AddressSource
{
    /// <summary>It was chosen among those of the search.</summary>
    Search = 1,

    /// <summary>Somebody wrote it.</summary>
    ByHand = 2,
}
