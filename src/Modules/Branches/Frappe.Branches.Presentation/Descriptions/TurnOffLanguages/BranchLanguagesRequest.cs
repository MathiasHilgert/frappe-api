using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Descriptions.TurnOffLanguages.TurnOffLanguages;

namespace Frappe.Branches.Presentation.Descriptions.TurnOffLanguages;

/// <summary>How the description of a branch is translated, in place of what was chosen before.</summary>
/// <param name="TurnedOff">
/// The languages it is not translated to. Whoever reads one of them is shown the original; an empty list turns all on.
/// </param>
internal sealed record BranchLanguagesRequest(IReadOnlyList<string> TurnedOff)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var languages =
            TurnedOff?.Count > BranchErrors.MaxTurnedOff
                ? v.Field("turnedOff", Result.Failure<IReadOnlyList<Locale>>(BranchErrors.TooManyLanguages))
                : v.Values("turnedOff", TurnedOff, Locale.Create);
        return v.Build(() => new Command(id, languages));
    }
}
