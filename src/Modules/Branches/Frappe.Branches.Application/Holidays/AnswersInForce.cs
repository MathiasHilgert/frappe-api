using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Rosters;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Branches.Application.Holidays;

/// <summary>What a branch answered of the holidays ahead, for whoever changes all its time at once: a launch, or a conversion.</summary>
internal sealed class AnswersInForce(IHolidayQuestions questions, IRosterRepository rosters, ICurrentPrincipal caller)
{
    /// <summary>Before the branch and its schedule are held, as whoever answers does.</summary>
    public async ValueTask HoldAsync(CancellationToken cancellationToken) =>
        await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);

    /// <summary>
    /// It is put in service, and nobody heard them until now: tells the ones that stand. The others are forgotten, since the closure of the
    /// branch had ended them for whoever heard them.
    /// </summary>
    /// <param name="schedule">The one of the branch.</param>
    /// <param name="today">The day of work it is there.</param>
    /// <param name="now">The instant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask TellAsync(
        Schedule schedule,
        DateOnly today,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(schedule);
        foreach (var question in await questions.ListFromAsync(today, cancellationToken))
        {
            if (question.AnswerOf(schedule.Id) is not { } said)
                continue;

            if (schedule.Stands(question.Holiday, said))
                question.TellAnswerOf(schedule.Id, now);
            else
                question.CountsNoMore(schedule.Id, isInService: false, now);
        }
    }

    /// <summary>Its dates changed: the ones that stand no more are forgotten, and others hear it.</summary>
    /// <param name="schedule">The one of the branch.</param>
    /// <param name="isInService">Whether it works, so others heard them.</param>
    /// <param name="today">The day of work it is there.</param>
    /// <param name="now">The instant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask ForgetWhatNoLongerStandsAsync(
        Schedule schedule,
        bool isInService,
        DateOnly today,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(schedule);
        foreach (var question in await questions.ListFromAsync(today, cancellationToken))
        {
            if (question.AnswerOf(schedule.Id) is { } said && !schedule.Stands(question.Holiday, said))
                question.CountsNoMore(schedule.Id, isInService, now);
        }
    }
}
