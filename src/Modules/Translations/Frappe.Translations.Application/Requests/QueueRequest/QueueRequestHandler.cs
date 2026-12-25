using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Domain.Requests;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Requests.QueueRequest;

internal sealed class QueueRequestHandler(
    ITranslationRequestRepository requests,
    ITranslationProvider provider,
    IRequestAlarm alarm,
    TranslationSettings settings,
    TimeProvider time
) : ICommandHandler<QueueRequest, Result>
{
    public async ValueTask<Result> Handle(QueueRequest command, CancellationToken cancellationToken)
    {
        var languages = command.Languages ?? TargetLanguages.Of(command.Batch.Language, provider.Languages);
        Asked asked = new(command.AskedAs, command.Revision, command.Batch, languages);
        var now = time.GetUtcNow();
        var waiting = await requests.FindAsync(command.Subject, cancellationToken);
        if (waiting is null)
        {
            // With no language there is nothing to wait for, and nothing to tell.
            if (languages.Count == 0)
                return Result.Success;

            waiting = TranslationRequest.Queue(command.Subject, asked, settings.Times, now);
            requests.Add(waiting);
        }
        else if (!waiting.Replace(asked, settings.Times, now))
            return Result.Success;

        if (waiting.IsSettled)
            requests.Remove(waiting);
        else
            alarm.Set(waiting);

        return Result.Success;
    }
}
