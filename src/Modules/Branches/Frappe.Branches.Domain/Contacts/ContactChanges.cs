using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>
/// What changes of how the public reaches a branch. A field that is emptied is the one of its business again.
/// </summary>
internal sealed record ContactChanges
{
    /// <summary>All of it is of its business again.</summary>
    public static ContactChanges InheritAll { get; } =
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

    /// <summary>Whether it changes where somebody calls or writes to.</summary>
    public bool TouchHowItIsReached => Phone.IsMade || Whatsapp.IsMade || Email.IsMade;
}
