namespace Frappe.Translations.Domain.Texts;

/// <summary>How much is translated at once.</summary>
/// <param name="Texts">The most texts.</param>
/// <param name="Bytes">The most bytes of all of them, with their contexts: what a message and a provider take.</param>
internal sealed record BatchLimits(int Texts, int Bytes);
