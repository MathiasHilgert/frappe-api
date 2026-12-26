using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Domain.Requests.Events;

/// <summary>The texts of a request will not be in one of its languages.</summary>
[Metric("translations.request.language_given_up")]
internal sealed record LanguageGivenUp(AskedId AskedAs, RequestSubject Subject, Locale Language, FailureReason Reason)
    : IDomainEvent;
