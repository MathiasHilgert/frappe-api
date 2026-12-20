using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Holidays;

internal static class HolidayErrors
{
    public const string SuspiciousChangeCode = "geo.holidays.suspicious_change";

    public const string SourceSilentCode = "geo.holidays.source_silent";

    public static Error SourceSilent(HolidayCalendarId calendar, DateTimeOffset since) =>
        Error.Conflict(
            SourceSilentCode,
            $"The official source of the calendar {calendar.Value} has not answered since {since:yyyy-MM-dd HH:mm}Z."
        );

    public static Error SuspiciousChange(HolidayCalendarId calendar, string reason, string? version)
    {
        var kept = $"The calendar {calendar.Value} was kept as it was: {reason}";
        var message = version is null
            ? kept
            : $$"""{{kept}} To accept it, add { "year": {{Year(calendar)}}, "version": "{{version}}" } to "accepted" in holidays/{{calendar.Value[..2]}}.json.""";
        return Error.Conflict(SuspiciousChangeCode, message);
    }

    private static string Year(HolidayCalendarId calendar) => calendar.Value.Split('/')[^1];
}
