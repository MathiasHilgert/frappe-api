using System.Text.Json.Serialization;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>When something is open on a day.</summary>
/// <param name="Kind">Whether it is closed, open all day, or open by shifts.</param>
/// <param name="Shifts">When it is by shifts, and only then.</param>
internal sealed record DayRequest([property: JsonRequired] DayKind Kind, IReadOnlyList<ShiftRequest>? Shifts = null)
{
    private const string KindField = "kind";
    private const string ShiftsField = "shifts";

    public Result<DayHours> Read()
    {
        // Two of them at once are read as one that is none.
        if (!Enum.IsDefined(Kind))
            return Wrong(KindField, TimetableErrors.DayInvalid);

        if (Kind is not DayKind.Shifts)
        {
            if (Shifts is { Count: > 0 })
                return Wrong(ShiftsField, TimetableErrors.ShiftsNotSaid);

            return Kind is DayKind.AllDay ? DayHours.AllDay : DayHours.Closed;
        }

        // A list that is too long is one mistake, and is not looked into.
        if (Shifts?.Count > DayHours.MaxShifts)
            return Wrong(ShiftsField, TimetableErrors.TooManyShifts);

        var v = new RequestValidator();
        var shifts = v.Values(ShiftsField, Shifts, shift => Shift.Read(shift?.From, shift?.To));
        var read = v.Build(() => shifts);
        if (read.IsFailure)
            return read.Error;

        var day = DayHours.Create(read.Value);
        return day.IsFailure ? Wrong(ShiftsField, day.Error) : day;
    }

    private static Error Wrong(string field, Error error) =>
        Error.Validation([new FieldError(field, error.Code, error.Message)]);
}
