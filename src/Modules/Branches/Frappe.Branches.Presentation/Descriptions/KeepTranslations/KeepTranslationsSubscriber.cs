using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts.Events;
using Command = Frappe.Branches.Application.Descriptions.KeepTranslations.KeepTranslations;

namespace Frappe.Branches.Presentation.Descriptions.KeepTranslations;

/// <summary>
/// Every translation of the platform arrives here, and only those of a branch are of this module. One of a description
/// that was taken away, or of a branch that was deleted, is of no use any more.
/// </summary>
[AlreadyHandled(BranchErrors.NoDescriptionCode)]
[AlreadyHandled(BranchErrors.NotFoundCode)]
internal sealed class KeepTranslationsSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<TextsTranslatedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<TextsTranslatedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var answer = incoming.Payload;
        if (DescriptionSubject.Read(answer.Subject) is not { } branch)
            return Result.Success;

        var language = Locale.Create(answer.Language);
        if (language.IsFailure)
            return language.Error;

        return await handler.Handle(
            new(
                branch,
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
