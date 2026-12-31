using Frappe.Branches.Domain.Holidays;

namespace Frappe.Branches.Application.Holidays.ListBranchHolidays;

/// <summary>The next holidays, by date.</summary>
/// <param name="Holidays">The holidays of the places of the branches.</param>
/// <param name="MissingCalendars">The places and years nobody knows yet, as <c>AR-14/2027</c>: unknown, and not free of
/// holidays.</param>
internal sealed record BranchHolidaysResponse(
    IReadOnlyList<BranchHolidaysResponse.BranchHoliday> Holidays,
    IReadOnlyList<string> MissingCalendars
)
{
    /// <summary>A holiday, with the branches of its place.</summary>
    /// <param name="Calendar">The country or the division whose calendar lists it.</param>
    /// <param name="Key">Its key in that calendar.</param>
    /// <param name="Date">The day it is kept.</param>
    /// <param name="Name">What it is called.</param>
    /// <param name="IsDayOff">Whether the law gives the day off.</param>
    /// <param name="IsCommercial">Whether it is a day that people buy, as Mother's Day.</param>
    /// <param name="IsAsked">Whether somebody is asked for it. One that is not may be answered too.</param>
    /// <param name="Branches">The branches that keep it.</param>
    internal sealed record BranchHoliday(
        string Calendar,
        string Key,
        DateOnly Date,
        string Name,
        bool IsDayOff,
        bool IsCommercial,
        bool IsAsked,
        IReadOnlyList<BranchOnAHoliday> Branches
    );

    /// <summary>What a branch does on a holiday.</summary>
    /// <param name="BranchId">The branch.</param>
    /// <param name="Answer">What it does. None while nobody said it: its normal hours count.</param>
    /// <param name="LastYear">What it did the last time, to propose it.</param>
    internal sealed record BranchOnAHoliday(Guid BranchId, HolidayAnswer? Answer, HolidayAnswer? LastYear);
}
