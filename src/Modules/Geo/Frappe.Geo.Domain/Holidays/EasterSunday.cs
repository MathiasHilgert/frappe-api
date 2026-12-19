namespace Frappe.Geo.Domain.Holidays;

/// <summary>Western Easter Sunday, by the anonymous Gregorian computus.</summary>
internal static class EasterSunday
{
    public static DateOnly Of(int year)
    {
        var golden = year % 19;
        var century = year / 100;
        var rest = year % 100;
        var leapCenturies = century / 4;
        var centuryRest = century % 4;
        var correction = (century + 8) / 25;
        var moon = (century - correction + 1) / 3;
        var epact = ((19 * golden) + century - leapCenturies - moon + 15) % 30;
        var weekday = (32 + (2 * centuryRest) + (2 * (rest / 4)) - epact - (rest % 4)) % 7;
        var shift = (golden + (11 * epact) + (22 * weekday)) / 451;
        var month = (epact + weekday - (7 * shift) + 114) / 31;
        var day = ((epact + weekday - (7 * shift) + 114) % 31) + 1;
        return new DateOnly(year, month, day);
    }
}
