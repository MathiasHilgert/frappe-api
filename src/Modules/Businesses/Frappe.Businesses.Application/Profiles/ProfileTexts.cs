using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Profiles;

/// <summary>What the texts of a profile said at some moment, to know afterwards which ones changed.</summary>
internal sealed record ProfileTexts(TranslatedText? Phrase, TranslatedText? Description)
{
    public static ProfileTexts None { get; } = new(Phrase: null, Description: null);

    public static ProfileTexts Of(Profile profile) => new(profile.Phrase, profile.Description);

    public TranslatedText? Written(ProfileText text) => text is ProfileText.Phrase ? Phrase : Description;
}
