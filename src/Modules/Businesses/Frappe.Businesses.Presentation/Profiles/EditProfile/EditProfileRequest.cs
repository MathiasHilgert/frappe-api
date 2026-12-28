using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Profiles.EditProfile.EditProfile;

namespace Frappe.Businesses.Presentation.Profiles.EditProfile;

/// <summary>
/// What to change of the profile, with the names it is read with. What is not sent stays as it is, and
/// <see langword="null"/> takes away what may be empty.
/// </summary>
internal sealed class EditProfileRequest : PartialRequest
{
    /// <summary>What it is called.</summary>
    [MapsTo<BusinessName>]
    public string? Name
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>What it is above all: a code of <c>/v1/business-types</c>.</summary>
    [MapsTo<BusinessTypeCode>]
    public string? MainType
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>What else it is: every other code there will be, up to two.</summary>
    public IReadOnlyList<string>? OtherTypes
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>
    /// The language it writes in from now on. A text that is not sent too stays in the language it was written in.
    /// </summary>
    [MapsTo<Locale>]
    public string? Language
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>The line under its name.</summary>
    [MapsTo<Phrase>]
    public string? Phrase
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>What it tells of itself.</summary>
    [MapsTo<Description>]
    public string? Description
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>Its logo. It is seen in seconds, and the one before until then.</summary>
    public EditLogoRequest? Logo
    {
        get;
        init => field = Sent(value);
    }

    /// <summary>How the public reaches it.</summary>
    public EditContactRequest? Contact
    {
        get;
        init => field = Sent(value);
    }

    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        ProfileChanges changes = new()
        {
            Name = IsSent(nameof(Name)) ? v.Field("name", BusinessName.Create(Name)) : null,
            MainType = IsSent(nameof(MainType)) ? v.Field("mainType", BusinessTypeCode.Create(MainType)) : null,
            OtherTypes = IsSent(nameof(OtherTypes)) ? ReadOtherTypes(v) : null,
            Language = IsSent(nameof(Language)) ? v.Field("language", Locale.Create(Language)) : null,
            Phrase = IsSent(nameof(Phrase)) ? ReadPhrase(v) : default,
            Description = IsSent(nameof(Description)) ? ReadDescription(v) : default,
            Logo = IsSent(nameof(Logo)) ? Change<PictureId>.To(Logo is null ? null : new(Logo.PictureId)) : default,
            Contact = IsSent(nameof(Contact)) ? Contact?.Read(v) ?? ContactChanges.RemoveAll : new(),
        };
        return v.Build(() => new Command(changes));
    }

    private Change<Phrase> ReadPhrase(RequestValidator v) =>
        Change<Phrase>.To(Phrase is null ? null : v.Field("phrase", Domain.Profiles.Phrase.Create(Phrase)));

    private Change<Description> ReadDescription(RequestValidator v) =>
        Change<Description>.To(
            Description is null ? null : v.Field("description", Domain.Profiles.Description.Create(Description))
        );

    /// <summary>A list that is too long is one mistake, and is not looked into.</summary>
    private IReadOnlyList<BusinessTypeCode> ReadOtherTypes(RequestValidator v) =>
        OtherTypes?.Count > TypesChosen.MaxOthers
            ? v.Field("otherTypes", Result.Failure<IReadOnlyList<BusinessTypeCode>>(TypesChosen.TooMany))
            : v.Values("otherTypes", OtherTypes ?? [], BusinessTypeCode.Create);
}
