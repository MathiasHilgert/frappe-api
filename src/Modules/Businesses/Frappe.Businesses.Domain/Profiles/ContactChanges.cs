using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What changes of how the public reaches a business.</summary>
internal sealed record ContactChanges
{
    /// <summary>Nobody reaches it any more.</summary>
    public static ContactChanges RemoveAll { get; } =
        new()
        {
            Phone = Change<PhoneNumber>.To(null),
            Whatsapp = Change<PhoneNumber>.To(null),
            Email = Change<ContactEmail>.To(null),
            Website = Change<Website>.To(null),
            Instagram = Change<InstagramUser>.To(null),
            Facebook = Change<FacebookUser>.To(null),
            Tiktok = Change<TikTokUser>.To(null),
            X = Change<XUser>.To(null),
        };

    public Change<PhoneNumber> Phone { get; init; }

    public Change<PhoneNumber> Whatsapp { get; init; }

    public Change<ContactEmail> Email { get; init; }

    public Change<Website> Website { get; init; }

    public Change<InstagramUser> Instagram { get; init; }

    public Change<FacebookUser> Facebook { get; init; }

    public Change<TikTokUser> Tiktok { get; init; }

    public Change<XUser> X { get; init; }
}
