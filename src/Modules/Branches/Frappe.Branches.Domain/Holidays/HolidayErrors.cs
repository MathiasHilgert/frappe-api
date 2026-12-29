using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Holidays;

internal static class HolidayErrors
{
    public const string UnknownCode = "branches.holiday.unknown";
    public const string AnswerUnknownCode = "branches.holiday.answer_unknown";
    public const string HoursNeededCode = "branches.holiday.hours_needed";
    public const string HoursNotExpectedCode = "branches.holiday.hours_not_expected";
    public const string UntilCode = "branches.holiday.until_invalid";

    public static readonly Error Unknown = Error.NotFound(
        UnknownCode,
        "The place of the branch keeps no such holiday that day."
    );

    public static readonly Error AnswerUnknown = Error.Validation(
        AnswerUnknownCode,
        "A branch opens asUsual, is closed or has otherHours, and only one of them."
    );

    public static readonly Error HoursNeeded = Error.Validation(
        HoursNeededCode,
        "Other hours are said, and open on that day. A day with none is closed."
    );

    public static readonly Error HoursNotExpected = Error.Validation(
        HoursNotExpectedCode,
        "Only the answer otherHours says hours."
    );

    public static readonly Error Until = Error.Validation(
        UntilCode,
        "The holidays are asked for up to a day of the next year, written as 2027-06-30."
    );
}
