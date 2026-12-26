using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Contracts.Events;
using Frappe.Translations.Domain.Requests.Events;

namespace Frappe.Translations.Application.Requests.RunRequest;

internal sealed class LanguageGivenUpPublisher : IPublisher<LanguageGivenUp, TranslationFailedV1>
{
    public TranslationFailedV1 Map(LanguageGivenUp domainEvent) =>
        new(
            domainEvent.AskedAs.Value,
            domainEvent.Subject.Value,
            domainEvent.Language.Value,
            domainEvent.Reason.Told()
        );
}
