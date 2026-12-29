using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Branches.Application.Holidays;

/// <summary>
/// What the business was asked and answered of the holidays of a day, held by whoever is about to change that day. "As usual" loads
/// nothing, so the day keeps no trace of it: once hours are loaded it is forgotten here, or it would come back when they are deleted. The
/// other answers are told from the day itself.
/// </summary>
internal sealed class AnswersOfADay(IHolidayQuestions questions, IRosterRepository rosters, ICurrentPrincipal caller)
{
    private readonly List<HolidayQuestion> _held = [];

    /// <summary>
    /// Before any schedule is held. Whoever answers holds the row of the business too, so an answer that is being given is heard.
    /// </summary>
    public async ValueTask HoldAsync(DateOnly day, CancellationToken cancellationToken)
    {
        _held.Clear();
        if (!await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken))
            return;

        _held.AddRange(await questions.ListOfAsync(day, cancellationToken));
    }

    /// <summary>The one of a holiday. None when nobody asked nor answered it yet.</summary>
    public HolidayQuestion? Of(Holiday holiday) => _held.Find(question => question.Holiday == holiday);

    /// <summary>Hours were loaded that day for a branch.</summary>
    /// <param name="branch">The branch.</param>
    /// <param name="answered">The holiday that they answer; none when somebody loaded them by hand.</param>
    public void ForgetAsUsual(BranchId branch, Holiday? answered = null)
    {
        foreach (var question in _held)
        {
            if (question.Holiday != answered && question.AnswerOf(branch) is HolidayAnswer.AsUsual)
                question.Forget(branch);
        }
    }
}
