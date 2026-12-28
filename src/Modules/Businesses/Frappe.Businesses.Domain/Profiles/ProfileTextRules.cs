using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What a person translates follows the rules of the text it translates: it is shown in the same place.</summary>
internal static class ProfileTextRules
{
    public static Result<TranslatableText> Translation(this ProfileText text, string? value)
    {
        if (text is ProfileText.Phrase)
        {
            var phrase = Phrase.Create(value);
            return phrase.IsSuccess ? TranslatableText.Create(phrase.Value.Value) : phrase.Error;
        }

        var description = Description.Create(value);
        return description.IsSuccess ? TranslatableText.Create(description.Value.Value) : description.Error;
    }
}
