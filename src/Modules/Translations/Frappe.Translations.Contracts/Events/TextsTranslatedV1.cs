using Frappe.Platform.Contracts;

namespace Frappe.Translations.Contracts.Events;

/// <summary>
/// The texts of a request, in one language. Every module that asks for texts gets those of all: drop what is of a subject
/// that is not yours. It carries the texts because nobody else has them.
/// </summary>
/// <param name="RequestId">What the asker called the request.</param>
/// <param name="Subject">Which text it is.</param>
/// <param name="Language">The language they are in now.</param>
/// <param name="Texts">Every text of the request.</param>
[Event("translations.texts.translated")]
public sealed record TextsTranslatedV1(
    Guid RequestId,
    string Subject,
    string Language,
    IReadOnlyList<TranslatedItem> Texts
) : IIntegrationEvent;
