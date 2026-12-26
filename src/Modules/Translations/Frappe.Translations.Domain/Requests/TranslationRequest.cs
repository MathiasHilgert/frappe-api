using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Requests.Events;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Domain.Requests;

/// <summary>
/// Texts that wait to be translated, of one subject. It lives until every language is told and no longer: the texts are of
/// whoever asked, and nothing of them stays here.
/// </summary>
[NotAudited("A queue: what a business writes, and what it takes of a translation, is audited where it is kept.")]
internal sealed class TranslationRequest : AggregateRoot<TranslationRequestId>
{
    private readonly List<RequestedLanguage> _languages = [];

    private TranslationRequest(TranslationRequestId id, RequestSubject subject)
        : base(id)
    {
        Subject = subject;
        Batch = null!;
    }

    public RequestSubject Subject { get; private set; }

    /// <summary>What whoever asked calls the request. It goes back in every answer.</summary>
    public AskedId AskedAs { get; private set; }

    /// <summary>Which change of the text it is. Messages arrive in any order, so only a higher one takes its place.</summary>
    public RequestRevision Revision { get; private set; }

    /// <summary>The texts, with the language they are written in.</summary>
    public TextBatch Batch { get; private set; }

    public DateTimeOffset AskedAt { get; private set; }

    /// <summary>When it is translated, or asked for again.</summary>
    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset GivesUpAt { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>The languages it still waits for.</summary>
    public IReadOnlyList<RequestedLanguage> Languages => _languages;

    public bool IsSettled => _languages.Count == 0;

    /// <summary>A number of the request alone, to move its times apart from those of the others.</summary>
    private byte Seed => Id.Value.ToByteArray()[^1];

    public static TranslationRequest Queue(RequestSubject subject, Asked asked, RequestTimes times, DateTimeOffset now)
    {
        var request = new TranslationRequest(TranslationRequestId.New(), subject);
        request.Start(asked, times, now);
        return request;
    }

    /// <summary>
    /// Takes the place of the request that waits, which nobody translates any more, and waits again from now. Says whether
    /// it did: one that is not newer arrived late, or twice.
    /// </summary>
    public bool Replace(Asked asked, RequestTimes times, DateTimeOffset now)
    {
        if (!asked.Revision.IsAfter(Revision))
            return false;

        Start(asked, times, now);
        return true;
    }

    /// <summary>Takes the languages nobody is translating. None when another worker has them all.</summary>
    public IReadOnlyList<Locale> Take(RequestTimes times, DateTimeOffset now)
    {
        List<Locale> taken = [];
        foreach (var language in _languages.Where(one => one.TakenUntil is not { } until || until <= now))
        {
            language.Take(now + times.Lease);
            taken.Add(language.Language);
        }

        return taken;
    }

    /// <summary>Tells the translations of one language, which is then done.</summary>
    /// <param name="language">The language.</param>
    /// <param name="translations">What each text says there, by its key.</param>
    public void Tell(Locale language, IReadOnlyDictionary<string, string> translations)
    {
        if (Remove(language))
            Raise(
                new TextsTranslated(
                    AskedAs,
                    Subject,
                    Batch.Language,
                    language,
                    [.. Batch.Texts.Select(text => new TextInLanguage(text, translations[text.Key]))]
                )
            );
    }

    /// <summary>Tells that there will be no translation to one language, which is then done.</summary>
    public void GiveUp(Locale language, FailureReason reason)
    {
        if (Remove(language))
            Raise(new LanguageGivenUp(AskedAs, Subject, language, reason));
    }

    /// <summary>Leaves a language nobody answered for, to ask again.</summary>
    public void Release(Locale language) => _languages.Find(one => one.Language == language)?.Release();

    /// <summary>
    /// Says when to ask again for what nobody answered, later each time, or gives it up when its time ended. None when
    /// there is nothing left.
    /// </summary>
    /// <param name="atLeast">What the provider asked to wait, when it said it.</param>
    /// <param name="now">Now.</param>
    public DateTimeOffset? AskAgain(TimeSpan? atLeast, DateTimeOffset now) =>
        Next(
            () =>
            {
                Attempts++;
                var delay = RetryDelays.After(Attempts, Seed);
                return atLeast > delay ? atLeast.Value : delay;
            },
            now
        );

    /// <summary>
    /// Says when to ask again for what there was no room for. It is no failed try, so the next one is not further away for
    /// it: many texts that come at once are translated one after another.
    /// </summary>
    /// <param name="room">How long until there is room.</param>
    /// <param name="now">Now.</param>
    public DateTimeOffset? WaitForRoom(TimeSpan room, DateTimeOffset now) =>
        Next(() => RetryDelays.ForRoom(room, Seed), now);

    /// <summary>
    /// Is due again now: it should have been translated a while ago and nobody did, so what had to wake the module was
    /// lost.
    /// </summary>
    public void Wake(DateTimeOffset now) => DueAt = now;

    private DateTimeOffset? Next(Func<TimeSpan> delay, DateTimeOffset now)
    {
        if (now >= GivesUpAt)
        {
            foreach (var language in _languages.Select(one => one.Language).ToList())
                GiveUp(language, FailureReason.Unavailable);
        }

        if (IsSettled)
            return null;

        // What another worker has is looked at when its time ends: if it died, nobody else would.
        if (_languages.TrueForAll(one => one.TakenUntil > now))
            return DueAt = _languages.Min(one => one.TakenUntil!.Value);

        var next = now + delay();
        DueAt = next < GivesUpAt ? next : GivesUpAt;
        return DueAt;
    }

    private void Start(Asked asked, RequestTimes times, DateTimeOffset now)
    {
        AskedAs = asked.As;
        Revision = asked.Revision;
        Batch = asked.Batch;
        AskedAt = now;
        DueAt = now + times.Quiet;
        GivesUpAt = now + times.Quiet + times.Life;
        Attempts = 0;

        // A language that goes on is the same one: it is a row, and a row is not written again next to itself.
        _languages.RemoveAll(one => !asked.Languages.Contains(one.Language));
        _languages.ForEach(one => one.Release());
        _languages.AddRange(
            asked
                .Languages.Distinct()
                .Where(language => !_languages.Exists(one => one.Language == language))
                .Select(language => new RequestedLanguage(language))
        );
    }

    private bool Remove(Locale language) => _languages.RemoveAll(one => one.Language == language) > 0;
}
