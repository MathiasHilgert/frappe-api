using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays.Events;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays;

/// <summary>
/// What a business is asked of a holiday, and what each of its branches answers. It changes no hours: silence and "as
/// usual" look the same in a schedule, and only here they are told apart.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class HolidayQuestion : AggregateRoot<HolidayQuestionId>
{
    /// <summary>How many days before it is asked.</summary>
    public const int DaysBefore = 15;

    /// <summary>How many days before whoever did not answer is reminded.</summary>
    public const int DaysOfTheReminder = 3;

    private readonly List<HolidayReply> _replies = [];

    private HolidayQuestion(HolidayQuestionId id, string calendar, string key, DateOnly day)
        : base(id)
    {
        Calendar = calendar;
        Key = key;
        Day = day;
    }

    /// <summary>The place whose calendar lists it. It is a code, and the audit keeps it.</summary>
    [Auditable]
    public string Calendar { get; private set; }

    /// <summary>What it is in that calendar. The audit calls the question by it.</summary>
    [Auditable, AuditName]
    public string Key { get; private set; }

    public DateOnly Day { get; private set; }

    /// <summary>When whoever was left was reminded.</summary>
    public DateOnly? RemindedOn { get; private set; }

    /// <summary>Whether the place keeps it that day no more.</summary>
    public bool IsGone { get; private set; }

    /// <summary>The day it is kept now, when it moved.</summary>
    public DateOnly? MovedTo { get; private set; }

    /// <summary>One for each branch that was asked, or that answered.</summary>
    public IReadOnlyList<HolidayReply> Replies => _replies;

    public Holiday Holiday => new(Calendar, Key, Day);

    public static HolidayQuestion Of(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return new(HolidayQuestionId.New(), holiday.Calendar, holiday.Key, holiday.Day);
    }

    public HolidayAnswer? AnswerOf(BranchId branch) => _replies.Find(reply => reply.BranchId == branch)?.Answer;

    /// <summary>
    /// Asks for the branches that nobody was asked for, and reminds once of the ones that were and did not answer. It
    /// is run every day: with nothing new it does nothing.
    /// </summary>
    /// <param name="waiting">The branches that need an answer now.</param>
    /// <param name="today">The day it is.</param>
    /// <param name="now">The instant.</param>
    public void Ask(IReadOnlyCollection<BranchId> waiting, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(waiting);
        if (IsGone)
            return;

        var reminder = Day.AddDays(-DaysOfTheReminder);
        BranchId[] unanswered =
        [
            .. waiting.Where(branch =>
                _replies.Exists(reply => reply.BranchId == branch && reply.Answer is null && reply.AskedOn < reminder)
            ),
        ];
        BranchId[] added = [.. waiting.Where(branch => !_replies.Exists(reply => reply.BranchId == branch))];
        if (unanswered.Length > 0 && RemindedOn is null && today >= reminder)
        {
            RemindedOn = today;
            Raise(new HolidayReminded(Holiday, unanswered, now));
        }

        if (added.Length == 0)
            return;

        _replies.AddRange(added.Select(branch => new HolidayReply(branch, Answer: null, today)));
        Raise(new HolidayAsked(Holiday, added, now));
    }

    /// <summary>
    /// Asks for one that is there since now: it was put in service, or came from another place. Nobody is reminded of
    /// the others by it.
    /// </summary>
    public void AskAlso(BranchId branch, DateOnly today, DateTimeOffset now)
    {
        if (IsGone || _replies.Exists(reply => reply.BranchId == branch))
            return;

        _replies.Add(new HolidayReply(branch, Answer: null, today));
        Raise(new HolidayAsked(Holiday, [branch], now));
    }

    /// <summary>
    /// A branch works again after it was closed: what it was asked then is forgotten, unless it answered. Its closure
    /// ended it for whoever heard it.
    /// </summary>
    public void StartsAgain(BranchId branch) =>
        _replies.RemoveAll(reply => reply.BranchId == branch && reply.Answer is null);

    /// <summary>
    /// A branch went where this holiday is not kept, so nobody waits for its answer and "as usual" says nothing. What
    /// it closed, or its other hours, stay loaded and answered: somebody looks at them.
    /// </summary>
    /// <param name="branch">The branch.</param>
    /// <param name="isInService">Whether it works, so others heard what it said.</param>
    /// <param name="now">The instant.</param>
    public void IsNotOf(BranchId branch, bool isInService, DateTimeOffset now)
    {
        if (AnswerOf(branch) is HolidayAnswer.AsUsual)
            CountsNoMore(branch, isInService, now);
        else
            StartsAgain(branch);
    }

    /// <summary>What a branch does that day. The last answer counts.</summary>
    /// <param name="branch">The branch.</param>
    /// <param name="answer">What it does.</param>
    /// <param name="isInService">Whether it works, so others hear of it.</param>
    /// <param name="now">The instant.</param>
    public void Answer(BranchId branch, HolidayAnswer answer, bool isInService, DateTimeOffset now)
    {
        var before = _replies.Find(reply => reply.BranchId == branch);
        if (before?.Answer == answer)
            return;

        _replies.RemoveAll(reply => reply.BranchId == branch);
        _replies.Add(new(branch, answer, before?.AskedOn));
        if (isInService)
            Raise(new HolidayAnswered(Holiday, branch, answer, now));
    }

    /// <summary>A branch is put in service: others hear what it said while they did not hear of it.</summary>
    public void TellAnswerOf(BranchId branch, DateTimeOffset now)
    {
        if (AnswerOf(branch) is { } said)
            Raise(new HolidayAnswerTold(Holiday, branch, said, now));
    }

    /// <summary>
    /// What a branch said is not so any more, and others hear it. It is as if it had not answered, nor been asked.
    /// </summary>
    /// <param name="branch">The branch.</param>
    /// <param name="isInService">Whether it works, so others heard what it said.</param>
    /// <param name="now">The instant.</param>
    public void CountsNoMore(BranchId branch, bool isInService, DateTimeOffset now)
    {
        if (AnswerOf(branch) is null)
            return;

        _replies.RemoveAll(reply => reply.BranchId == branch);
        if (isInService)
            Raise(new HolidayUnanswered(Holiday, branch, now));
    }

    /// <summary>The place keeps it that day after all. It says whether that is news.</summary>
    public bool IsBack()
    {
        var wasGone = IsGone;
        (IsGone, MovedTo) = (false, null);
        return wasGone;
    }

    /// <summary>The place keeps it another day, or not at all. It says whether that is news.</summary>
    public bool IsNoLonger(DateOnly? movedTo)
    {
        if (IsGone && MovedTo == movedTo)
            return false;

        (IsGone, MovedTo) = (true, movedTo);
        return true;
    }
}
