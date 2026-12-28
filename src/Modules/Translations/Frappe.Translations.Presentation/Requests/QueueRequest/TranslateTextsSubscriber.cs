using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application;
using Frappe.Translations.Contracts.Commands;
using Frappe.Translations.Domain.Requests;
using Command = Frappe.Translations.Application.Requests.QueueRequest.QueueRequest;

namespace Frappe.Translations.Presentation.Requests.QueueRequest;

/// <summary>Two first requests of one subject may be written at once: the one that lost finds the other the next time.</summary>
[RetryOn(RequestErrors.AlreadyWaitingCode)]
internal sealed class TranslateTextsSubscriber(ICommandHandler<Command, Result> handler, TranslationSettings settings)
    : ISubscriber<TranslateTextsV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<TranslateTextsV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var asked = incoming.Payload;
        var subject = RequestSubject.Create(asked.Subject);
        if (subject.IsFailure)
            return subject.Error;

        var languages = Requested.Languages(asked.TargetLanguages);
        if (languages.IsFailure)
            return languages.Error;

        var batch = Requested.Batch(asked.SourceLanguage, languages.Value, asked.Texts, settings.Limits);
        if (batch.IsFailure)
            return batch.Error;

        return await handler.Handle(
            new(subject.Value, new(asked.RequestId), new(asked.Revision), batch.Value, languages.Value),
            cancellationToken
        );
    }
}
