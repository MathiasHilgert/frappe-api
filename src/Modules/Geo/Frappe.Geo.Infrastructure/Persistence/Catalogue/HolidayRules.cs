using System.Globalization;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>What a holidays file must agree on with itself and with its country before anything is loaded.</summary>
internal static class HolidayRules
{
    public static readonly string[] Kinds = ["fixed", "nth-weekday", "easter", "hebrew", "islamic"];
    public static readonly string[] Moves = ["to-monday"];

    // The column of a holiday's key, less the suffix of a second day in the same year.
    private const int LongestKey = 78;

    private const int LongestLunarMonth = 30;

    // Any leap year: a fixed day is valid when some year has it.
    private const int LeapYear = 2000;

    public static void Check(CatalogueContent content)
    {
        foreach (var (code, holidays) in content.Holidays)
        {
            var file = $"holidays/{code}.json";
            CatalogueRules.Require(content.Countries.ContainsKey(code), file, "there is no file of that country.");
            CatalogueRules.Require(
                holidays is { OfficialTypes: not null, Categories: not null, Communities: not null, Rules: not null },
                file,
                "officialTypes, categories, communities and rules are all needed, empty when there are none."
            );
            foreach (var (category, entry) in holidays.Categories)
            {
                CatalogueRules.Require(entry is not null, file, $"{category} has no content.");
                CatalogueRules.Name(file, category, entry.Name);
            }

            foreach (var (community, name) in holidays.Communities)
                CatalogueRules.Name(file, community, name);

            foreach (var (type, category) in holidays.OfficialTypes)
                CatalogueRules.Require(
                    holidays.Categories.ContainsKey(category),
                    file,
                    $"the official type '{type}' names a category the file does not list."
                );

            HashSet<string> keys = new(StringComparer.Ordinal);
            foreach (var rule in holidays.Rules)
                Rule(file, holidays, keys, rule);

            foreach (var rule in holidays.Rules)
                CatalogueRules.Require(
                    !Generated(holidays, keys, rule.Key),
                    file,
                    $"{rule.Key} is a key the job could give another holiday: a category and a day, or a key and -2."
                );

            foreach (var correction in holidays.Reviewed ?? [])
                Correction(file, holidays, keys, correction);
        }
    }

    // The keys the job makes up: a line of the official file no rule names, and the second day of a rule in a year.
    private static bool Generated(HolidaysFile holidays, HashSet<string> keys, string key) =>
        (key.EndsWith("-2", StringComparison.Ordinal) && keys.Contains(key[..^2]))
        || holidays.Categories.Keys.Any(category =>
            key.Length == category.Length + 6
            && key.StartsWith(category + "-", StringComparison.Ordinal)
            && DateOnly.TryParseExact(
                $"2000-{key[^5..]}",
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _
            )
        );

    private static void Correction(
        string file,
        HolidaysFile holidays,
        HashSet<string> keys,
        ReviewedHolidayFile correction
    )
    {
        CatalogueRules.Require(
            correction.Key is { Length: > 0 and <= LongestKey },
            file,
            $"a correction of {correction.Year} has no key, or one longer than {LongestKey} characters."
        );
        CatalogueRules.Require(
            correction.Category is null || holidays.Categories.ContainsKey(correction.Category),
            file,
            $"the correction of {correction.Key} names a category the file does not list."
        );
        CatalogueRules.Require(
            correction.Date is not { } date || date.Year == correction.Year,
            file,
            $"the correction of {correction.Key} has a date out of its year."
        );
        if (correction.Name is { } name)
            CatalogueRules.Name(file, correction.Key, name);

        // A key no rule has is a holiday of that year alone, so the correction has to say all of it.
        CatalogueRules.Require(
            correction.Date is null
                || keys.Contains(correction.Key)
                || correction is { Name: not null, Category: not null },
            file,
            $"the correction of {correction.Key} adds a holiday without its name and its category."
        );
    }

    private static void Rule(string file, HolidaysFile holidays, HashSet<string> keys, HolidayRuleFile rule)
    {
        CatalogueRules.Require(
            rule.Key is { Length: > 0 and <= LongestKey },
            file,
            $"a rule has no key, or one longer than {LongestKey} characters."
        );
        CatalogueRules.Require(
            !holidays.OfficialTypes.Values.Contains(rule.Category, StringComparer.Ordinal)
                || rule.Matches is { Count: > 0 },
            file,
            $"{rule.Key} is of a category the official file speaks for, and says no name the file gives it."
        );
        CatalogueRules.Require(
            rule is { Category: not null, Date: not null },
            file,
            $"{rule.Key} has no category or no date."
        );
        CatalogueRules.Require(keys.Add(rule.Key), file, $"{rule.Key} is listed twice.");
        CatalogueRules.Name(file, rule.Key, rule.Name);
        CatalogueRules.Require(
            holidays.Categories.ContainsKey(rule.Category),
            file,
            $"{rule.Key} is of a category the file does not list."
        );
        CatalogueRules.Require(
            rule.Community is null || holidays.Communities.ContainsKey(rule.Community),
            file,
            $"{rule.Key} names a community the file does not list."
        );
        CatalogueRules.Require(
            Kinds.Contains(rule.Date.Kind, StringComparer.Ordinal),
            file,
            $"{rule.Key} has a date of a kind no rule knows."
        );
        CatalogueRules.Require(
            rule.Move is null || Moves.Contains(rule.Move, StringComparer.Ordinal),
            file,
            $"{rule.Key} moves in a way no rule knows."
        );
        Date(file, rule);
    }

    private static void Date(string file, HolidayRuleFile rule)
    {
        CatalogueRules.Require(
            !string.Equals(rule.Date.Kind, "nth-weekday", StringComparison.Ordinal)
                || (
                    !int.TryParse(rule.Date.Weekday, CultureInfo.InvariantCulture, out _)
                    && Enum.TryParse<DayOfWeek>(rule.Date.Weekday, ignoreCase: true, out _)
                ),
            file,
            $"{rule.Key} names no weekday."
        );
        CatalogueRules.Require(
            string.Equals(rule.Date.Kind, "easter", StringComparison.Ordinal)
                || (
                    rule.Date.Month is >= 1 and <= 12
                    && (
                        string.Equals(rule.Date.Kind, "nth-weekday", StringComparison.Ordinal)
                        || rule.Date.Day is >= 1 and <= 31
                    )
                ),
            file,
            $"{rule.Key} has a month or a day out of range."
        );
        CatalogueRules.Require(
            !string.Equals(rule.Date.Kind, "fixed", StringComparison.Ordinal)
                || rule.Date.Month is (< 1) or (> 12)
                || rule.Date.Day <= DateTime.DaysInMonth(LeapYear, rule.Date.Month),
            file,
            $"{rule.Key} falls on a day its month never has."
        );
        CatalogueRules.Require(
            rule.Date.Kind is not ("hebrew" or "islamic") || rule.Date.Day <= LongestLunarMonth,
            file,
            $"{rule.Key} falls on a day its month never has."
        );
        CatalogueRules.Require(
            !string.Equals(rule.Date.Kind, "nth-weekday", StringComparison.Ordinal)
                || rule.Date.Week is (>= -4 and <= -1) or (>= 1 and <= 4),
            file,
            $"{rule.Key} counts a week every month does not have: it is 1 to 4 from the start, or -1 to -4 from the end."
        );
    }
}
