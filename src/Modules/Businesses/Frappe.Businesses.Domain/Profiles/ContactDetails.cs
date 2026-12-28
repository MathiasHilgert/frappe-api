namespace Frappe.Businesses.Domain.Profiles;

/// <summary>How the public reaches a business and where it follows it. Everything in it is optional, and is shown.</summary>
internal sealed record ContactDetails
{
    public PhoneNumber? Phone { get; init; }

    public PhoneNumber? Whatsapp { get; init; }

    public ContactEmail? Email { get; init; }

    public Website? Website { get; init; }

    public InstagramUser? Instagram { get; init; }

    public FacebookUser? Facebook { get; init; }

    public TikTokUser? Tiktok { get; init; }

    public XUser? X { get; init; }
}
