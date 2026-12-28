namespace Frappe.Businesses.Application.Businesses;

/// <summary>How the public reaches a business and where it follows it.</summary>
internal sealed record PublicContact(
    string? Phone,
    string? Whatsapp,
    string? Email,
    string? Website,
    SocialAccount? Instagram,
    SocialAccount? Facebook,
    SocialAccount? Tiktok,
    SocialAccount? X
);
