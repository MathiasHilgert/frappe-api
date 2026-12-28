using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Http;

namespace Frappe.Businesses.Presentation.Businesses.CreateBusiness;

/// <summary>How the public reaches the business. All of it is optional, and all of it is shown.</summary>
/// <param name="Phone">With the code of its country.</param>
/// <param name="Whatsapp">With the code of its country, as the telephone.</param>
/// <param name="Email">Where the public writes to.</param>
/// <param name="Website">Its site.</param>
/// <param name="Instagram">Its user in Instagram, and not a link.</param>
/// <param name="Facebook">Its page in Facebook, and not a link.</param>
/// <param name="Tiktok">Its user in TikTok, and not a link.</param>
/// <param name="X">Its user in X, and not a link.</param>
internal sealed record ContactRequest(
    [property: MapsTo<PhoneNumber>] string? Phone = null,
    [property: MapsTo<PhoneNumber>] string? Whatsapp = null,
    [property: MapsTo<ContactEmail>] string? Email = null,
    [property: MapsTo<Website>] string? Website = null,
    [property: MapsTo<InstagramUser>] string? Instagram = null,
    [property: MapsTo<FacebookUser>] string? Facebook = null,
    [property: MapsTo<TikTokUser>] string? Tiktok = null,
    [property: MapsTo<XUser>] string? X = null
)
{
    /// <summary>What it says, with the errors of each field under <c>contact</c>.</summary>
    public ContactDetails Read(RequestValidator v)
    {
        ArgumentNullException.ThrowIfNull(v);
        return new()
        {
            Phone = Phone is null ? null : v.Field("contact.phone", PhoneNumber.Create(Phone)),
            Whatsapp = Whatsapp is null ? null : v.Field("contact.whatsapp", PhoneNumber.Create(Whatsapp)),
            Email = Email is null ? null : v.Field("contact.email", ContactEmail.Create(Email)),
            Website = Website is null ? null : v.Field("contact.website", Domain.Profiles.Website.Create(Website)),
            Instagram = Instagram is null ? null : v.Field("contact.instagram", InstagramUser.Create(Instagram)),
            Facebook = Facebook is null ? null : v.Field("contact.facebook", FacebookUser.Create(Facebook)),
            Tiktok = Tiktok is null ? null : v.Field("contact.tiktok", TikTokUser.Create(Tiktok)),
            X = X is null ? null : v.Field("contact.x", XUser.Create(X)),
        };
    }
}
