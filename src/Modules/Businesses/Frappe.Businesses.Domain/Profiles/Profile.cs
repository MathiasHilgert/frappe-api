using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// What a business says of itself: its name, what it is, its texts and how to reach it. It belongs to the business and
/// has its id; who owns it and whether it is open are of <see cref="Business"/>, which changes apart.
/// </summary>
[AuditReadBy(BusinessPermissions.View)]
internal sealed class Profile : AggregateRoot<BusinessId>
{
    private readonly List<BusinessTypeCode> _otherTypes = [];

    private Profile(BusinessId id, BusinessName name, BusinessTypeCode mainType, Locale language)
        : base(id)
    {
        Name = name;
        MainType = mainType;
        Language = language;
    }

    public BusinessName Name { get; private set; }

    public BusinessTypeCode MainType { get; private set; }

    public IReadOnlyList<BusinessTypeCode> OtherTypes => _otherTypes;

    /// <summary>The language the business writes in, and is spoken to in when nobody asks for another.</summary>
    public Locale Language { get; private set; }

    public TranslatedText? Phrase { get; private set; }

    public TranslatedText? Description { get; private set; }

    public PhoneNumber? Phone { get; private set; }

    public PhoneNumber? Whatsapp { get; private set; }

    public ContactEmail? Email { get; private set; }

    public Website? Website { get; private set; }

    public InstagramUser? Instagram { get; private set; }

    public FacebookUser? Facebook { get; private set; }

    public TikTokUser? Tiktok { get; private set; }

    public XUser? X { get; private set; }

    public static Profile Of(BusinessId id, ProfileDraft draft)
    {
        var profile = new Profile(id, draft.Name, draft.Types.Main, draft.Language)
        {
            Phrase = draft.Phrase?.In(draft.Language),
            Description = draft.Description?.In(draft.Language),
            Phone = draft.Contact.Phone,
            Whatsapp = draft.Contact.Whatsapp,
            Email = draft.Contact.Email,
            Website = draft.Contact.Website,
            Instagram = draft.Contact.Instagram,
            Facebook = draft.Contact.Facebook,
            Tiktok = draft.Contact.Tiktok,
            X = draft.Contact.X,
        };
        profile._otherTypes.AddRange(draft.Types.Others);
        return profile;
    }
}
