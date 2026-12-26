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
    IAfterCommit afterCommit,
    TranslationSettings settings,
    TimeProvider time
) : ICommandHandler<RunRequest, Result>
{
    /// <summary>A month: a worker that was down longer than a request lives still tells that it gave up.</summary>
    private const int LongestWaitHours = 30 * 24;

    /// <summary>From when a request that still waits is a person's business.</summary>
    private static readonly TimeSpan LateAfter = TimeSpan.FromHours(1);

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
        var hasFailed = false;
        if (taken.Value is { } work)
        {
            // All are asked before the first is told: telling opens a transaction, and nobody asks inside one.
            List<Task<IReadOnlyList<LanguageOutcome>>> asked =
            [
                .. work.Languages.Select(language =>
                    desk.TranslateAsync(
                        work.Asker,
                        Haste.Later,
                        work.Batch,
                        [language],
                        settings.Times.Lease / 2,
                        cancellationToken
                    )
                ),
            ];
            await foreach (var ready in Task.WhenEach(asked).WithCancellation(cancellationToken))
            {
                var outcome = (await ready)[0];
                hasFailed |= outcome.Failure is FailureReason.Unavailable;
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
            token => EndAsync(command, hasFailed ? null : atLeast, atLeast, token),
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
        return Result.Of<TakenRequest?>(
            languages.Count == 0 ? null : new(request.Subject.Asker, request.Batch, languages)
        );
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
            case FailureReason.Unavailable or FailureReason.Busy:
                request.Release(outcome.Language);
                break;
            case { } reason:
                request.GiveUp(outcome.Language, reason);
                break;
        }

        if (outcome.Failure is not (FailureReason.Unavailable or FailureReason.Busy))
            Settled(request, outcome.Failure);

        if (request.IsSettled)
            requests.Remove(request);

        return Result.Success;
    }

    /// <summary>Sets when to ask again, if anything is left.</summary>
    /// <param name="command">The request.</param>
    /// <param name="room">How long until there is room, when that is all there was to wait for.</param>
    /// <param name="atLeast">What the provider asked to wait.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    private async ValueTask<Result> EndAsync(
        RunRequest command,
        TimeSpan? room,
        TimeSpan? atLeast,
        CancellationToken cancellationToken
    )
    {
        var request = await FindAsync(command, cancellationToken);
        if (request is null)
            return Result.Success;

        var now = time.GetUtcNow();
        var isLate = now - request.AskedAt > LateAfter;
        var left = request.Languages.Count;
        var next = room is { } wait ? request.WaitForRoom(wait, now) : request.AskAgain(atLeast, now);
        if (next is null)
        {
            requests.Remove(request);
            for (var language = 0; language < left; language++)
                Settled(request, FailureReason.Unavailable);
        }
        else
            alarm.Set(request);

        if (isLate)
            afterCommit.Run(TranslationsTelemetry.Late);

        return Result.Success;
    }

    private void Settled(TranslationRequest request, FailureReason? failure)
    {
        var waited = time.GetUtcNow() - request.AskedAt;
        afterCommit.Run(() => TranslationsTelemetry.Settled(waited, failure));
    }

    /// <summary>The request, when it still is the one the message is about.</summary>
    private async Task<TranslationRequest?> FindAsync(RunRequest command, CancellationToken cancellationToken) =>
        await requests.GetAsync(command.RequestId, cancellationToken) is { } request
        && request.Revision == command.Revision
            ? request
            : null;
}
