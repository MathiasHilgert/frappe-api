namespace Frappe.Translations.Contracts;

/// <summary>A text in another language.</summary>
/// <param name="Key">The key it was asked with.</param>
/// <param name="Text">What it says there.</param>
/// <param name="SourceFingerprint">
/// Which original it was translated from, as <c>TranslatedText.Fingerprint</c> says it: whoever keeps the text takes the
/// translation only if it is still the same.
/// </param>
public sealed record TranslatedItem(string Key, string Text, string SourceFingerprint);
