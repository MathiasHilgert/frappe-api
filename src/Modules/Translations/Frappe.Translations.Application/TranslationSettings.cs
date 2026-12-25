using Frappe.Translations.Domain.Requests;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application;

/// <summary>What whoever runs the platform may change of the module.</summary>
/// <param name="Remembered">How long a translation is remembered, for whoever asks for the same.</param>
/// <param name="Patience">How long somebody who asked on the spot waits, for everything.</param>
/// <param name="Limits">How much is translated at once.</param>
/// <param name="Times">The times of a request that waits.</param>
internal sealed record TranslationSettings(
    TimeSpan Remembered,
    TimeSpan Patience,
    BatchLimits Limits,
    RequestTimes Times
);
