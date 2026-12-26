using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Texts;

/// <summary>A text to translate.</summary>
/// <param name="Key">What whoever asks calls it by. It comes back with the translation.</param>
/// <param name="Text">What it says.</param>
/// <param name="Context">What it is and what surrounds it.</param>
internal sealed record SourceText(string Key, TranslatableText Text, TextContext Context);
