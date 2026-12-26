using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts.Events;
using Frappe.Widgets.Application.Widgets.TranslateDescription;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Widgets.KeepTranslations.KeepTranslations;

namespace Frappe.Widgets.Presentation.Widgets.KeepTranslations;

/// <summary>
/// Every translation of the platform arrives here, and only those of a description are of this module. One of a widget
/// that is gone, or archived, is of no use any more.
/// </summary>
[AlreadyHandled(WidgetErrors.NotFoundCode)]
[AlreadyHandled(WidgetErrors.NotActiveCode)]
internal sealed class KeepTranslationsSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<TextsTranslatedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<TextsTranslatedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var answer = incoming.Payload;
        if (DescriptionTranslator.WidgetOf(answer.Subject) is not { } widget)
            return Result.Success;

        var language = Locale.Create(answer.Language);
        if (language.IsFailure)
            return language.Error;

        return await handler.Handle(
            new(
                widget,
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
