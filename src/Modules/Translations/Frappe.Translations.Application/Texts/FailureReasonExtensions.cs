using Frappe.Translations.Contracts;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

internal static class FailureReasonExtensions
{
    /// <summary>The reason, as the other modules are told.</summary>
    public static string Told(this FailureReason reason) =>
        reason switch
        {
            FailureReason.NotSupported => LanguageTranslation.NotSupported,
            FailureReason.Rejected => LanguageTranslation.Rejected,
            _ => LanguageTranslation.Unavailable,
        };
}
