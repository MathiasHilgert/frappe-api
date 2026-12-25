using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Requests.Events;

/// <summary>The texts of a request are in one language more.</summary>
[Metric("translations.request.language_translated")]
internal sealed record TextsTranslated(
    AskedId AskedAs,
    RequestSubject Subject,
    Locale Source,
    Locale Language,
    IReadOnlyList<TextInLanguage> Texts
) : IDomainEvent;
