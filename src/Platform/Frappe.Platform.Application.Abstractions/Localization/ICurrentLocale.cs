using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>
/// The language of whoever caused the current work: what the caller asked for, then the tenant's default, then the
/// platform's. A message carries it, so work done later still speaks the language of the request that asked for it.
/// </summary>
public interface ICurrentLocale
{
    /// <summary>The language of the texts of the system: an error, a mail, a fixed label.</summary>
    Locale Locale { get; }

    /// <summary>
    /// The language of what a business writes, a <see cref="TranslatedText"/>. There are more of these: somebody from
    /// Brazil reads a menu in Portuguese, and an error in English. Work no request started has only the other one.
    /// </summary>
    Locale Reader => Locale;
}
