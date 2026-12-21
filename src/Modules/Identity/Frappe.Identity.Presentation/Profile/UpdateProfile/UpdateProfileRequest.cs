using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Profile.UpdateProfile.UpdateProfile;

namespace Frappe.Identity.Presentation.Profile.UpdateProfile;

/// <summary>What to change. What is not sent stays as it is.</summary>
/// <param name="GivenName">Their name.</param>
/// <param name="FamilyName">Their family name. An empty one takes it away.</param>
/// <param name="Locale">The language they are written in, such as <c>es-AR</c>.</param>
internal sealed record UpdateProfileRequest(
    [property: MapsTo<PersonName>] string? GivenName = null,
    [property: MapsTo<PersonName>] string? FamilyName = null,
    [property: MapsTo<Locale>] string? Locale = null
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var givenName = GivenName is null ? null : v.Field("givenName", PersonName.Create(GivenName));
        var familyName = FamilyName switch
        {
            null => FamilyNameChange.None,
            "" => FamilyNameChange.Remove,
            _ => FamilyNameChange.To(v.Field("familyName", PersonName.Create(FamilyName))),
        };
        var locale = Locale is null ? null : v.Field("locale", Platform.Domain.Locale.Create(Locale));
        return v.Build(() => new Command(givenName, familyName, locale));
    }
}
