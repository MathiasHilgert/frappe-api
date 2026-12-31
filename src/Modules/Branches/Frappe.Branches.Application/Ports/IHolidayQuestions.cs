using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;

namespace Frappe.Branches.Application.Ports;

/// <summary>
/// What the business of the work was asked of each holiday, and what it answered. Whoever changes any holds the row of the business
/// first, so two at once take turns, also for the one that nobody asked yet.
/// </summary>
internal interface IHolidayQuestions
{
    void Add(HolidayQuestion question);

    /// <summary>The ones of a day or later, to change them.</summary>
    Task<IReadOnlyList<HolidayQuestion>> ListFromAsync(DateOnly day, CancellationToken cancellationToken);

    /// <summary>The one of a holiday, to change it. None when nobody asked nor answered it yet.</summary>
    Task<HolidayQuestion?> FindAsync(Holiday holiday, CancellationToken cancellationToken);

    /// <summary>To look at: the ones between two days, both included.</summary>
    Task<IReadOnlyList<HolidayQuestion>> ListAsync(DateOnly first, DateOnly last, CancellationToken cancellationToken);

    /// <summary>The holidays from a day on that a branch was asked for and did not answer.</summary>
    Task<IReadOnlyList<Holiday>> ListUnansweredAsync(
        BranchId branch,
        DateOnly from,
        CancellationToken cancellationToken
    );
}
