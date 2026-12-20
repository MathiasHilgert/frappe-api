using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Domain;

namespace Frappe.Geo.UnitTests.Holidays;

/// <summary>A small country of rules, enough to tell every source apart.</summary>
internal static class HolidayFixtures
{
    public static readonly CountryCode Country = new("ZZ");

    public static readonly HolidayRule NewYear = Rule("new-year", "holiday", Fixed(1, 1), "Año Nuevo");

    public static readonly HolidayRule JewishNewYear = Rule(
        "rosh-hashanah",
        "non-working",
        new(RuleDateKind.Hebrew, 1, 1, 0, DayOfWeek.Sunday, 0),
        "Año Nuevo Judío"
    );

    public static readonly HolidayRule Flag = Rule("flag", "holiday", Fixed(6, 17), "Paso a la Inmortalidad") with
    {
        Move = MoveRule.ToMonday,
    };

    public static readonly HolidayRule Independence = Rule("independence", "holiday", Fixed(7, 9), "Independencia");

    public static readonly HolidayRule Christmas = Rule("christmas", "holiday", Fixed(12, 25), "Navidad");

    public static readonly HolidayRule MothersDay = Rule(
        "mothers-day",
        "commercial",
        new(RuleDateKind.NthWeekday, 10, 0, 3, DayOfWeek.Sunday, 0)
    );

    public static HolidayBook Book(
        IReadOnlyList<ReviewedHoliday>? reviewed = null,
        IReadOnlyList<AcceptedVersion>? accepted = null
    ) =>
        new(
            Country,
            "Etc/UTC",
            [NewYear, JewishNewYear, Flag, Independence, Christmas, MothersDay],
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["inamovible"] = "holiday",
                ["trasladable"] = "holiday",
                ["no_laborable"] = "non-working",
                ["turistico"] = "tourism",
            },
            reviewed ?? [],
            accepted ?? []
        );

    public static OfficialEdition Official(int year, params OfficialEntry[] entries) =>
        new(year, "https://ministry.test/file.json", "sha256:abc", "es", entries);

    public static LocalizedText Text(string english) =>
        LocalizedText.Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = english }).Value;

    public static RuleDate Fixed(int month, int day) => new(RuleDateKind.Fixed, month, day, 0, DayOfWeek.Sunday, 0);

    private static HolidayRule Rule(string key, string category, RuleDate date, params string[] matches) =>
        new(key, Text(key), category, null, null, date, MoveRule.None, matches);
}
