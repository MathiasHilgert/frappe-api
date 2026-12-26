using Frappe.Platform.Contracts;

namespace Frappe.Translations.Contracts.Events;

/// <summary>The texts of a request will not be in one language: a day went by, or nobody translates them to it.</summary>
/// <param name="RequestId">What the asker called the request.</param>
/// <param name="Subject">Which text it is.</param>
/// <param name="Language">The language there is nothing in.</param>
/// <param name="Reason">Why: <c>unavailable</c>, <c>not_supported</c> or <c>rejected</c>.</param>
[Event("translations.texts.failed")]
public sealed record TranslationFailedV1(Guid RequestId, string Subject, string Language, string Reason)
    : IIntegrationEvent;
