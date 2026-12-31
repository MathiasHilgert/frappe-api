namespace Frappe.Branches.Contracts.Data;

/// <summary>A branch, whole, as other modules hear of it. It says neither its address nor its contact.</summary>
/// <param name="State"><c>in_service</c> or <c>closed_for_good</c>.</param>
/// <param name="LastDay">The last day of work it serves, when somebody chose one.</param>
/// <param name="Name">What it is called next to its business.</param>
/// <param name="Type">How it is set up, by its code.</param>
/// <param name="Offers">The ways it serves: <c>eat_in</c>, <c>pickup</c> and <c>delivery</c>.</param>
/// <param name="Country">Its country, by its ISO 3166-1 code.</param>
/// <param name="Locality">Its city or its town, by its code in Geo.</param>
/// <param name="Neighbourhood">The area it says it is in.</param>
/// <param name="IsAddressPublic">Whether others may see more of its address than its city.</param>
/// <param name="Currency">The money it works in, by its ISO 4217 code.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="Tags">What it says it has, by its codes.</param>
public sealed record BranchData(
    string State,
    DateOnly? LastDay,
    string Name,
    string Type,
    IReadOnlyList<string> Offers,
    string Country,
    string Locality,
    string? Neighbourhood,
    bool IsAddressPublic,
    string Currency,
    string Language,
    IReadOnlyList<string> Tags
);
