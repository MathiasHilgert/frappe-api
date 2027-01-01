using Frappe.Branches.Domain.Contacts;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Profiles.EditBranchProfile;

/// <summary>
/// What to change of how the public reaches the branch. What is not sent stays as it is, and <see langword="null"/>
/// gives back the one of its business.
/// </summary>
internal sealed class EditBranchContactRequest : PartialRequest
{
    /// <summary>With the code of its country.</summary>
    [MapsTo<PhoneNumber>]
    public string? Phone
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>With the code of its country, as the telephone.</summary>
    [MapsTo<PhoneNumber>]
    public string? Whatsapp
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Where the public writes to.</summary>
    [MapsTo<ContactEmail>]
    public string? Email
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its site.</summary>
    [MapsTo<Website>]
    public string? Website
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its user in Instagram, and not a link.</summary>
    [MapsTo<InstagramUser>]
    public string? Instagram
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its page in Facebook, and not a link.</summary>
    [MapsTo<FacebookUser>]
    public string? Facebook
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its user in TikTok, and not a link.</summary>
    [MapsTo<TikTokUser>]
    public string? Tiktok
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its user in X, and not a link.</summary>
    [MapsTo<XUser>]
    public string? X
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>What it says, with the errors of each field under <c>contact</c>.</summary>
    public ContactChanges Read(RequestValidator v)
    {
        ArgumentNullException.ThrowIfNull(v);
        return new()
        {
            Phone = Read(v, nameof(Phone), "contact.phone", Phone, PhoneNumber.Create),
            Whatsapp = Read(v, nameof(Whatsapp), "contact.whatsapp", Whatsapp, PhoneNumber.Create),
            Email = Read(v, nameof(Email), "contact.email", Email, ContactEmail.Create),
            Website = Read(v, nameof(Website), "contact.website", Website, Domain.Contacts.Website.Create),
            Instagram = Read(v, nameof(Instagram), "contact.instagram", Instagram, InstagramUser.Create),
            Facebook = Read(v, nameof(Facebook), "contact.facebook", Facebook, FacebookUser.Create),
            Tiktok = Read(v, nameof(Tiktok), "contact.tiktok", Tiktok, TikTokUser.Create),
            X = Read(v, nameof(X), "contact.x", X, XUser.Create),
        };
    }

    private Change<T> Read<T>(
        RequestValidator v,
        string property,
        string field,
        string? value,
        Func<string?, Result<T>> create
    )
        where T : class =>
        IsSent(property) ? Change<T>.To(value is null ? null : v.Field(field, create(value))) : default;
}
