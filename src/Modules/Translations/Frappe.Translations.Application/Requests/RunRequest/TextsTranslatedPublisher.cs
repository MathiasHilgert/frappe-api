using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Frappe.Translations.Contracts;
using Frappe.Translations.Contracts.Events;
using Frappe.Translations.Domain.Requests.Events;

namespace Frappe.Translations.Application.Requests.RunRequest;

internal sealed class TextsTranslatedPublisher : IPublisher<TextsTranslated, TextsTranslatedV1>
{
    public TextsTranslatedV1 Map(TextsTranslated domainEvent) =>
        new(
            domainEvent.AskedAs.Value,
            domainEvent.Subject.Value,
            domainEvent.Language.Value,
            [
                .. domainEvent.Texts.Select(text => new TranslatedItem(
                    text.Original.Key,
                    text.Translation,
                    TranslatedText.FingerprintOf(domainEvent.Source, text.Original.Text)
                )),
            ]
        );
}
