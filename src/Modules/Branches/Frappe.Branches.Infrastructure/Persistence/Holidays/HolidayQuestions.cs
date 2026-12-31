using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Holidays;

internal sealed class HolidayQuestions(BranchesDbContext context) : IHolidayQuestions
{
    public void Add(HolidayQuestion question) => context.HolidayQuestions.Add(question);

    public async Task<IReadOnlyList<HolidayQuestion>> ListFromAsync(
        DateOnly day,
        CancellationToken cancellationToken
    ) =>
        await context
            .HolidayQuestions.AsSplitQuery()
            .Where(question => question.Day >= day)
            .ToListAsync(cancellationToken);

    public Task<HolidayQuestion?> FindAsync(Holiday holiday, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return context
            .HolidayQuestions.AsSplitQuery()
            .SingleOrDefaultAsync(
                question =>
                    question.Day == holiday.Day && question.Calendar == holiday.Calendar && question.Key == holiday.Key,
                cancellationToken
            );
    }

    public async Task<IReadOnlyList<HolidayQuestion>> ListAsync(
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    ) =>
        await context
            .HolidayQuestions.AsNoTracking()
            .AsSplitQuery()
            .Where(question => question.Day >= first && question.Day <= last)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Holiday>> ListUnansweredAsync(
        BranchId branch,
        DateOnly from,
        CancellationToken cancellationToken
    )
    {
        var unanswered = await context
            .HolidayQuestions.AsNoTracking()
            .Where(question =>
                question.Day >= from
                && !question.IsGone
                && question.Replies.Any(reply => reply.BranchId == branch && reply.Answer == null)
            )
            .Select(question => new
            {
                question.Calendar,
                question.Key,
                question.Day,
            })
            .ToListAsync(cancellationToken);
        return [.. unanswered.Select(one => new Holiday(one.Calendar, one.Key, one.Day))];
    }
}
