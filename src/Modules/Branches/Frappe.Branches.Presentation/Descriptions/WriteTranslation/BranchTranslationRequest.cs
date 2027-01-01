using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Descriptions.WriteTranslation.WriteTranslation;

namespace Frappe.Branches.Presentation.Descriptions.WriteTranslation;

/// <summary>Writes the description of a branch in another language. No machine replaces it.</summary>
/// <param name="Text">What it says there. It is as long as the original may be.</param>
internal sealed record BranchTranslationRequest([property: MapsTo<Description>] string Text)
{
    public Result<Command> ToCommand(BranchId id, string language)
    {
        var v = new RequestValidator();
        var to = v.Field("language", Locale.Create(language));
        var translation = v.Field("text", Description.Create(Text));
        return v.Build(() => new Command(id, to, translation.AsTranslation()));
    }
}
