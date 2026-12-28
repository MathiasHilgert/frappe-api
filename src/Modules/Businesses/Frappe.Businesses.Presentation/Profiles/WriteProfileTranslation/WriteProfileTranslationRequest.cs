using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Profiles.WriteProfileTranslation.WriteProfileTranslation;

namespace Frappe.Businesses.Presentation.Profiles.WriteProfileTranslation;

/// <summary>Writes a text of the profile in another language. No machine replaces it.</summary>
/// <param name="Text">What it says there. It is as long as the original may be.</param>
internal sealed record WriteProfileTranslationRequest(string Text)
{
    public Result<Command> ToCommand(ProfileText which, string language)
    {
        var v = new RequestValidator();
        var to = v.Field("language", Locale.Create(language));
        var translation = v.Field("text", which.Translation(Text));
        return v.Build(() => new Command(which, to, translation));
    }
}
