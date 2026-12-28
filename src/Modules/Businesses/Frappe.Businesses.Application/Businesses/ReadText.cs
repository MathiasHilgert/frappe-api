using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>What a business wrote, in the closest language there is to the one of whoever reads.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Language">The language it is in, which may be another than the one that was asked for.</param>
internal sealed record ReadText(string Text, string Language)
{
    public static ReadText? Of(TranslatedText? written, ICurrentLocale current) =>
        written is null ? null : new(written.For(current.Reader), written.LanguageFor(current.Reader).Value);
}
