namespace Frappe.Businesses.Contracts;

/// <summary>What a business says of itself.</summary>
/// <param name="IsActive">
/// Whether it works. One that is closed and may still be opened again, or that support suspended, does not: neither does
/// anything of it.
/// </param>
/// <param name="Name">What it is called. A name is never translated.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="Types">The codes of what it is, the main one first.</param>
/// <param name="Description">How it tells itself, when it does.</param>
/// <param name="Contact">How the public reaches it.</param>
public sealed record BusinessFacts(
    bool IsActive,
    string Name,
    string Language,
    IReadOnlyList<string> Types,
    BusinessText? Description,
    BusinessContact Contact
);
