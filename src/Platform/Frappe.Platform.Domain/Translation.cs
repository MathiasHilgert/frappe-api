namespace Frappe.Platform.Domain;

/// <summary>A <see cref="TranslatedText"/> in one of the languages it was translated to.</summary>
/// <param name="Text">What it says.</param>
/// <param name="By">Who wrote it.</param>
/// <param name="Of">The fingerprint of the original it was translated from.</param>
public sealed record Translation(string Text, TranslationAuthor By, string Of);
