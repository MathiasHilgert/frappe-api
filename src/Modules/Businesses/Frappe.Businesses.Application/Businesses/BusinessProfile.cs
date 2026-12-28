namespace Frappe.Businesses.Application.Businesses;

/// <summary>What a business says of itself.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="MainType">What it is above all.</param>
/// <param name="OtherTypes">What else it is.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="Phrase">The line under its name.</param>
/// <param name="Description">What it tells of itself.</param>
/// <param name="Logo">Its logo; none when it has not chosen one.</param>
/// <param name="Contact">How the public reaches it. All of it is shown.</param>
internal sealed record BusinessProfile(
    string Name,
    NamedType MainType,
    IReadOnlyList<NamedType> OtherTypes,
    string Language,
    ReadText? Phrase,
    ReadText? Description,
    BusinessLogo? Logo,
    PublicContact Contact
);
