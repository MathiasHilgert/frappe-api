using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Branches.Application.Holidays;

/// <summary>
/// What the business was asked and answered of the holidays of a day, held by whoever is about to change that day. The
/// last thing that somebody did counts. "As usual" loads nothing, so the day keeps no trace of it: it would come back
/// when what was loaded over it is deleted.
/// </summary>
internal sealed class AnswersOfADay(IHolidayQuestions questions, IRosterRepository rosters, ICurrentPrincipal caller)
{
    private readonly List<HolidayQuestion> _held = [];

    /// <summary>
    /// Before any schedule is held. Whoever answers holds the row of the business too, so an answer that is being given
    /// is heard.
    /// </summary>
    public async ValueTask HoldAsync(DateOnly day, CancellationToken cancellationToken)
    {
        _held.Clear();
        if (!await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken))
            return;

        _held.AddRange(await questions.ListOfAsync(day, cancellationToken));
    }

    /// <summary>The one of a holiday, which begins when nobody asked nor answered it yet.</summary>
    public HolidayQuestion Of(Holiday holiday)
    {
        if (_held.Find(question => question.Holiday == holiday) is { } asked)
            return asked;

        var question = HolidayQuestion.Of(holiday);
        questions.Add(question);
        _held.Add(question);
        return question;
    }

    /// <summary>
    /// The day of a branch is left with nothing loaded: its holidays that are near and that nobody said anything of are
    /// asked at once, so nobody takes its normal hours for confirmed until the next run of the job.
    /// </summary>
    /// <param name="held">The branch, with its schedule as it is now.</param>
    /// <param name="kept">The holidays of that day in its city.</param>
    /// <param name="now">The instant.</param>
    public void AskWhatIsLeft(HeldSchedule held, KeptHolidays kept, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(held);
        Candidate candidate = new(new(held.Branch, held.Schedule, held.HasStops), now);
        if (!candidate.IsInService)
            return;

        foreach (var holiday in candidate.Awaited(kept).ToList())
            Of(holiday).AskAlso(held.Branch.Id, candidate.Today, now);
    }

    /// <summary>
    /// The day of a branch changed: what it had said of it and is not so any more is forgotten, and others hear it.
    /// </summary>
    /// <param name="held">The branch, with its schedule as it is now.</param>
    /// <param name="now">The instant.</param>
    /// <param name="answered">The holiday that is being answered; none when somebody changed the day by hand.</param>
    public void ForgetWhatNoLongerStands(HeldSchedule held, DateTimeOffset now, Holiday? answered = null)
    {
        ArgumentNullException.ThrowIfNull(held);
        var branch = held.Branch.Id;
        foreach (var question in _held.Where(question => question.Holiday != answered))
        {
            if (question.AnswerOf(branch) is { } said && !held.Schedule.Stands(question.Holiday, said))
                question.CountsNoMore(branch, held.IsInService, now);
        }
    }
}
