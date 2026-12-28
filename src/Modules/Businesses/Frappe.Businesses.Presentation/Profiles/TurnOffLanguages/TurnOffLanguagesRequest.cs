using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Businesses.Application.Profiles.TurnOffLanguages.TurnOffLanguages;

namespace Frappe.Businesses.Presentation.Profiles.TurnOffLanguages;

/// <summary>How a text of the profile is translated, in place of what was chosen before.</summary>
/// <param name="TurnedOff">
/// The languages it is not translated to. Whoever reads one of them is shown the original; an empty list turns all on.
/// </param>
internal sealed record TurnOffLanguagesRequest(IReadOnlyList<string> TurnedOff)
{
    public Result<Command> ToCommand(ProfileText which)
    {
        var v = new RequestValidator();
        var languages =
            TurnedOff?.Count > ProfileErrors.MaxTurnedOff
                ? v.Field("turnedOff", Result.Failure<IReadOnlyList<Locale>>(ProfileErrors.TooManyLanguages))
                : v.Values("turnedOff", TurnedOff, Locale.Create);
        return v.Build(() => new Command(which, languages));
    }
}
