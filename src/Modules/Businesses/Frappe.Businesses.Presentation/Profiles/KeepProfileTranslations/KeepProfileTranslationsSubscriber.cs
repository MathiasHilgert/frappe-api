using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts.Events;
using Command = Frappe.Businesses.Application.Profiles.KeepProfileTranslations.KeepProfileTranslations;

namespace Frappe.Businesses.Presentation.Profiles.KeepProfileTranslations;

/// <summary>
/// Every translation of the platform arrives here, and only those of a profile are of this module. One of a text that the
/// business took away, or of a business that was erased, is of no use any more.
/// </summary>
[AlreadyHandled(ProfileErrors.NoTextCode)]
[AlreadyHandled(BusinessErrors.NotFoundCode)]
internal sealed class KeepProfileTranslationsSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<TextsTranslatedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<TextsTranslatedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var answer = incoming.Payload;
        if (ProfileSubject.Read(answer.Subject) is not { } subject)
            return Result.Success;

        var language = Locale.Create(answer.Language);
        if (language.IsFailure)
            return language.Error;

        return await handler.Handle(
            new(
                subject.Business,
                subject.Text,
                [
                    .. answer.Texts.Select(text => new MachineTranslation(
                        language.Value,
                        text.Text,
                        text.SourceFingerprint
                    )),
                ]
            ),
            cancellationToken
        );
    }
}
