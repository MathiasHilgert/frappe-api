using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>The seven days, also the ones it is closed.</summary>
internal sealed record WeekRequest(
    DayRequest Monday,
    DayRequest Tuesday,
    DayRequest Wednesday,
    DayRequest Thursday,
    DayRequest Friday,
    DayRequest Saturday,
    DayRequest Sunday
)
{
    public Result<Week> Read()
    {
        var v = new RequestValidator();
        Dictionary<DayOfWeek, DayHours> days = new()
        {
            [DayOfWeek.Monday] = Day("monday", Monday),
            [DayOfWeek.Tuesday] = Day("tuesday", Tuesday),
            [DayOfWeek.Wednesday] = Day("wednesday", Wednesday),
            [DayOfWeek.Thursday] = Day("thursday", Thursday),
            [DayOfWeek.Friday] = Day("friday", Friday),
            [DayOfWeek.Saturday] = Day("saturday", Saturday),
            [DayOfWeek.Sunday] = Day("sunday", Sunday),
        };
        var read = v.Build(() => days);
        return read.IsFailure ? read.Error : Week.Create(read.Value);

        DayHours Day(string name, DayRequest? day) => v.Field(name, day?.Read() ?? TimetableErrors.DaysMissing);
    }
}
