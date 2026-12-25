using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Domain.Requests;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Requests.RunRequest;

/// <summary>
/// Take, translate, tell, and set when to ask again: a short unit of work for each, with no transaction open while the
/// provider works. Each language is told as soon as it is ready. Only the last unit of work records the message as
/// handled, so a crash before it is delivered again, and what was taken is left to it when its time ends.
/// </summary>
/// <remarks>The provider remembers no key, so a message is never too old to run: what is paid twice is in the memory.</remarks>
[ExternalEffect(KeyRetentionHours = LongestWaitHours)]
internal sealed class RunRequestHandler(
    IUnitOfWorkScope unitOfWork,
    ITranslationRequestRepository requests,
    TranslationDesk desk,
    IRequestAlarm alarm,
    TranslationSettings settings,
    TimeProvider time
) : ICommandHandler<RunRequest, Result>
{
    /// <summary>A month: a worker that was down longer than a request lives still tells that it gave up.</summary>
    private const int LongestWaitHours = 30 * 24;

    public async ValueTask<Result> Handle(RunRequest command, CancellationToken cancellationToken)
    {
        var taken = await unitOfWork.RunAsync(
            token => TakeAsync(command, token),
            writesInbox: false,
            cancellationToken
        );
        if (taken.IsFailure)
            return taken.Error;

        TimeSpan? atLeast = null;
        if (taken.Value is { } work)
        {
            // All are asked before the first is told: telling opens a transaction, and nobody asks inside one.
            List<Task<IReadOnlyList<LanguageOutcome>>> asked =
            [
                .. work.Languages.Select(language =>
                    desk.TranslateAsync(work.Batch, [language], settings.Times.Lease / 2, cancellationToken)
                ),
            ];
            await foreach (var ready in Task.WhenEach(asked).WithCancellation(cancellationToken))
            {
                var outcome = (await ready)[0];
                if (outcome.RetryAfter > (atLeast ?? TimeSpan.Zero))
                    atLeast = outcome.RetryAfter;

                var told = await unitOfWork.RunAsync(
                    token => TellAsync(command, outcome, token),
                    writesInbox: false,
                    cancellationToken
                );
                if (told.IsFailure)
                    return told;
            }
        }

        return await unitOfWork.RunAsync(
            token => EndAsync(command, atLeast, token),
            writesInbox: true,
            cancellationToken
        );
    }

    private async ValueTask<Result<TakenRequest?>> TakeAsync(RunRequest command, CancellationToken cancellationToken)
    {
        var request = await FindAsync(command, cancellationToken);
        if (request is null)
            return Result.Of<TakenRequest?>(null);

        var languages = request.Take(settings.Times, time.GetUtcNow());
        return Result.Of<TakenRequest?>(languages.Count == 0 ? null : new(request.Batch, languages));
    }

    private async ValueTask<Result> TellAsync(
        RunRequest command,
        LanguageOutcome outcome,
        CancellationToken cancellationToken
    )
    {
        // The text changed while it was translated: what came of the old one is of no use, and it is remembered.
        var request = await FindAsync(command, cancellationToken);
        if (request is null)
            return Result.Success;

        switch (outcome.Failure)
        {
            case null:
                request.Tell(outcome.Language, outcome.Texts);
                break;
            case FailureReason.Unavailable:
                request.Release(outcome.Language);
                break;
            case { } reason:
                request.GiveUp(outcome.Language, reason);
                break;
        }

        if (request.IsSettled)
            requests.Remove(request);

        return Result.Success;
    }

    private async ValueTask<Result> EndAsync(RunRequest command, TimeSpan? atLeast, CancellationToken cancellationToken)
    {
        var request = await FindAsync(command, cancellationToken);
        if (request is null)
            return Result.Success;

        if (request.AskAgain(atLeast, time.GetUtcNow()) is null)
            requests.Remove(request);
        else
            alarm.Set(request);

        return Result.Success;
    }

    /// <summary>The request, when it still is the one the message is about.</summary>
    private async Task<TranslationRequest?> FindAsync(RunRequest command, CancellationToken cancellationToken) =>
        await requests.GetAsync(command.RequestId, cancellationToken) is { } request
        && request.Revision == command.Revision
            ? request
            : null;
}
