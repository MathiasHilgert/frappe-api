using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Domain;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

/// <summary>
/// Translates texts, whoever asks and however they wait: first what is remembered, then the provider, and what it
/// answers is remembered at once, so what is asked again after a failure is only what was missing.
/// </summary>
internal sealed class TranslationDesk(
    ITranslationProvider provider,
    ICallAllowance allowance,
    IContentMemory memory,
    TranslationSettings settings,
    IAfterCommit afterCommit,
    TimeProvider time
)
{
    /// <summary>
    /// Part of the key of what is remembered. Another way of telling the provider the context is another number, or what
    /// was translated with the old one would be taken for good.
    /// </summary>
    private const string RulesVersion = "1";

    private const int CallsAtOnce = 8;

    private static readonly IReadOnlyDictionary<string, string> Nothing = new Dictionary<string, string>(
        StringComparer.Ordinal
    );

    /// <summary>Translates to every language asked for, and gives up what is not there within the time.</summary>
    public async Task<IReadOnlyList<LanguageOutcome>> TranslateAsync(
        Asker asker,
        Haste haste,
        TextBatch batch,
        IReadOnlyList<Locale> languages,
        TimeSpan patience,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(languages);
        RefuseAnOpenTransaction();
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(patience);

        // The context travels once by call, so only the texts that share one go together.
        var given = TargetLanguages.Of(batch.Language, provider.Languages);
        var groups = batch.Texts.GroupBy(text => text.Context).ToList();
        var work =
            from language in languages.Distinct()
            where given.Contains(language)
            from texts in groups
            select (Language: language, Texts: texts);
        ConcurrentBag<LanguageOutcome> parts = [];
        await Parallel.ForEachAsync(
            work,
            new ParallelOptions { MaxDegreeOfParallelism = CallsAtOnce, CancellationToken = cancellationToken },
            async (one, _) =>
                parts.Add(await TranslateAsync(asker, haste, batch.Language, one.Language, one.Texts, limited.Token))
        );

        cancellationToken.ThrowIfCancellationRequested();
        var byLanguage = parts.ToLookup(one => one.Language);
        return
        [
            .. languages
                .Distinct()
                .Select(language =>
                    given.Contains(language)
                        ? OutcomeOf(language, byLanguage[language])
                        : new LanguageOutcome(language, Nothing, FailureReason.NotSupported)
                ),
        ];
    }

    /// <summary>One language is its parts together: with one missing there is none.</summary>
    private static LanguageOutcome OutcomeOf(Locale language, IEnumerable<LanguageOutcome> parts)
    {
        var all = parts.ToList();
        var failed = all.Where(part => part.Failure is not null).ToList();
        if (failed.Count == 0)
            return new(
                language,
                all.SelectMany(part => part.Texts).ToDictionary(StringComparer.Ordinal),
                Failure: null
            );

        // What the provider refuses it refuses tomorrow too: waiting for the rest would change nothing. And what is only
        // waiting for room has not failed, unless something else did.
        FailureReason[] worst = [FailureReason.Rejected, FailureReason.Unavailable, FailureReason.Busy];
        var reason = worst.First(one => failed.Exists(part => part.Failure == one));
        return new(language, Nothing, reason, failed.Max(part => part.RetryAfter));
    }

    private async Task<LanguageOutcome> TranslateAsync(
        Asker asker,
        Haste haste,
        Locale from,
        Locale to,
        IGrouping<TextContext, SourceText> group,
        CancellationToken limited
    )
    {
        Dictionary<string, string> found = new(StringComparer.Ordinal);
        List<SourceText> missing = [];
        try
        {
            foreach (var text in group)
            {
                if (await memory.RecallAsync<string>(KeyOf(from, to, text), limited) is { } remembered)
                    found[text.Key] = remembered;
                else
                    missing.Add(text);
            }

            if (found.Count > 0)
                TranslationsTelemetry.Remembered(found.Count);

            if (missing.Count == 0)
                return new(to, found, Failure: null);

            if (await allowance.TakeAsync(haste, limited) is { } wait)
                return new(to, Nothing, FailureReason.Busy, wait);

            ProviderRequest request = new(from, to, group.Key, [.. missing.Select(text => text.Text.Value)]);
            var started = time.GetTimestamp();
            var answer = await provider.TranslateAsync(request, limited);
            TranslationsTelemetry.Called(to, answer, time.GetElapsedTime(started));
            if (answer.Failure is { } failure)
                return new(to, Nothing, failure, answer.RetryAfter);

            TranslationsTelemetry.Paid(asker, to, request.Texts);
            foreach (var (text, translated) in missing.Zip(answer.Texts))
            {
                found[text.Key] = translated;
                // It is paid: it is remembered though whoever asked no longer waits.
                await memory.RememberAsync(
                    KeyOf(from, to, text),
                    translated,
                    settings.Remembered,
                    CancellationToken.None
                );
            }

            return new(to, found, Failure: null);
        }
        catch (OperationCanceledException)
        {
            // The time ended, or whoever asked left.
            return new(to, Nothing, FailureReason.Unavailable);
        }
    }

    /// <summary>
    /// Another module asks for this, where no analyzer sees it: a transaction of its own open for seconds would hold its
    /// rows and a connection. What waits for a commit runs at once when there is none to wait for.
    /// </summary>
    private void RefuseAnOpenTransaction()
    {
        var isOpen = true;
        afterCommit.Run(() => isOpen = false);
        if (isOpen)
        {
            throw new InvalidOperationException(
                "Texts are translated with no unit of work open: ask from a handler marked [ExternalEffect], between two of them."
            );
        }
    }

    private ContentKey KeyOf(Locale from, Locale to, SourceText text) =>
        ContentKey.Of(
            "translations.text",
            [
                RulesVersion,
                provider.Name,
                from.Language,
                to.Value,
                text.Text.Value,
                text.Context.Kind,
                .. text.Context.Surrounding,
            ]
        );
}
