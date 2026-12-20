using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>A holiday as the law describes it, and the names the official file gives it.</summary>
/// <param name="Key">What tells this holiday from the others, from year to year.</param>
/// <param name="Name">Its name.</param>
/// <param name="Category">Its category.</param>
/// <param name="Community">The community it applies to, when it applies to one.</param>
/// <param name="CommunityName">The name of that community.</param>
/// <param name="Date">When it falls.</param>
/// <param name="Move">How it moves when it falls on some weekdays.</param>
/// <param name="Matches">How the official file starts its name, any of them, folded.</param>
/// <param name="Division">The province or the local government it is a holiday of; none for a national one.</param>
internal sealed record HolidayRule(
    string Key,
    LocalizedText Name,
    string Category,
    string? Community,
    LocalizedText? CommunityName,
    RuleDate Date,
    MoveRule Move,
    IReadOnlyList<string> Matches,
    DivisionCode? Division = null
)
{
    /// <summary>The days it is kept in a year. A second one in the same year gets its own key.</summary>
    public IEnumerable<HolidayDraft> In(int year, bool isProvisional) =>
        Date.In(year)
            .Select(
                (nominal, index) =>
                {
                    var kept = Moved(nominal);
                    return new HolidayDraft(
                        index == 0 ? Key : $"{Key}-{index + 1}",
                        kept,
                        kept == nominal ? null : nominal,
                        Name,
                        Category,
                        Community,
                        CommunityName,
                        isProvisional
                    );
                }
            );

    private DateOnly Moved(DateOnly date) =>
        Move switch
        {
            MoveRule.ToMonday => date.DayOfWeek switch
            {
                DayOfWeek.Tuesday => date.AddDays(-1),
                DayOfWeek.Wednesday => date.AddDays(-2),
                DayOfWeek.Thursday => date.AddDays(4),
                DayOfWeek.Friday => date.AddDays(3),
                _ => date,
            },
            MoveRule.ToMondayOrFriday => date.DayOfWeek switch
            {
                DayOfWeek.Tuesday => date.AddDays(-1),
                DayOfWeek.Wednesday => date.AddDays(2),
                DayOfWeek.Thursday => date.AddDays(1),
                _ => date,
            },
            MoveRule.OffWeekend => date.DayOfWeek switch
            {
                DayOfWeek.Saturday => date.AddDays(-1),
                DayOfWeek.Sunday => date.AddDays(1),
                _ => date,
            },
            _ => date,
        };
}
