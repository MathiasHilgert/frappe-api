using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>
/// Puts the sources of one year together. The official file speaks for the categories it covers, and its lines take
/// the key of the rule whose name they start with; a line no rule names keeps a key of its own. The rules fill the
/// other categories, and a reviewed file has the last word on any single holiday.
/// </summary>
internal static class CalendarComposer
{
    public const string Rules = "rules";
    public const string ReviewedFile = "reviewed file";

    /// <summary>
    /// The calendar of a year: the country's, or a division's. An official file speaks for the country only; a
    /// division's holidays are its rules, fixed by its own law, so none of them is provisional and its calendar is
    /// a reviewed one.
    /// </summary>
    public static CalendarEdition Compose(
        HolidayBook book,
        int year,
        OfficialEdition? official,
        DivisionCode? division = null
    )
    {
        ArgumentNullException.ThrowIfNull(book);
        Dictionary<string, HolidayDraft> holidays = new(StringComparer.Ordinal);
        foreach (var rule in book.Rules.Where(rule => rule.Division == division))
        {
            var covered = division is null && book.IsOfficial(rule.Category);
            if (official is not null && covered)
                continue;

            foreach (var draft in rule.In(year, isProvisional: covered))
                holidays[draft.Key] = draft;
        }

        if (official is not null && division is null)
            foreach (var draft in FromOfficial(book, year, official))
                holidays[draft.Key] = draft;

        var reviewed = book
            .Reviewed.Where(correction => correction.Year == year && correction.Division == division)
            .ToList();
        foreach (var correction in reviewed)
        {
            // A correction of a holiday the official file left out names only its key and its day: the rule of
            // that key says the rest, so the correction is not lost.
            if (
                correction.Date is not null
                && !holidays.ContainsKey(correction.Key)
                && Ruled(book, year, correction.Key) is { } ruled
            )
                holidays[ruled.Key] = ruled;

            Correct(holidays, correction);
        }

        // The days of a division were read in its law and written in the reviewed file: no decree is awaited.
        var status = Status(reviewed.Count > 0 || division is not null, official is not null);
        var isAccepted =
            official is not null
            && book.Accepted.Any(accepted =>
                accepted.Year == year && string.Equals(accepted.Version, official.Version, StringComparison.Ordinal)
            );
        var source = official?.Source ?? Rules;
        return new(
            status,
            reviewed.Count > 0 ? $"{source}, {ReviewedFile}" : source,
            official?.Version,
            [.. holidays.Values],
            isAccepted
        );
    }

    /// <summary>Lower case, no accents, single spaces: how a file and a rule compare names.</summary>
    public static string Folded(string name) =>
        string.Join(' ', SearchText.Fold(name).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static List<HolidayDraft> FromOfficial(HolidayBook book, int year, OfficialEdition official)
    {
        var candidates = book
            .Rules.Where(rule => rule.Division is null && book.IsOfficial(rule.Category))
            .SelectMany(rule => rule.In(year, isProvisional: false).Select(draft => (Rule: rule, Draft: draft)))
            .ToList();
        List<HolidayDraft> drafts = [];
        foreach (var entry in official.Entries.OrderBy(entry => entry.Date))
        {
            var name = Folded(entry.Name);
            var match = candidates
                .Select(candidate => (Candidate: candidate, Length: Longest(candidate.Rule, name)))
                .Where(scored => scored.Length > 0)
                .OrderByDescending(scored => scored.Length)
                .ThenBy(scored => Math.Abs(scored.Candidate.Draft.Date.DayNumber - entry.Date.DayNumber))
                .Select(scored => ((HolidayRule Rule, HolidayDraft Draft)?)scored.Candidate)
                .FirstOrDefault();
            if (match is { } found)
            {
                candidates.Remove(found);
                var draft = found.Draft;
                var nominal = draft.OriginalDate ?? draft.Date;

                // A lunar day is where its community sees it: the computed one is an estimate, not a day it moved from.
                var isEstimate = found.Rule.Date.Kind is RuleDateKind.Hebrew or RuleDateKind.Islamic;
                drafts.Add(
                    draft with
                    {
                        Date = entry.Date,
                        OriginalDate = isEstimate || nominal == entry.Date ? null : nominal,
                        Category = entry.Category,
                    }
                );
                continue;
            }

            var named = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [official.Language] = entry.Name.Trim(),
            };
            var key = $"{entry.Category}-{entry.Date:MM-dd}";
            var text = LocalizedText.Create(named).Value;
            drafts.Add(new(key, entry.Date, null, text, entry.Category, null, null, IsProvisional: false));
        }

        // Two lines of one day and category, with no rule to tell them apart, are one holiday.
        return [.. drafts.DistinctBy(draft => draft.Key, StringComparer.Ordinal)];
    }

    // The longest start that names the line wins: "año nuevo judío" is not "año nuevo".
    private static int Longest(HolidayRule rule, string name) =>
        rule
            .Matches.Select(Folded)
            .Where(start => name.StartsWith(start, StringComparison.Ordinal))
            .Select(start => start.Length)
            .DefaultIfEmpty(0)
            .Max();

    private static HolidayDraft? Ruled(HolidayBook book, int year, string key) =>
        book
            .Rules.SelectMany(rule => rule.In(year, isProvisional: false))
            .FirstOrDefault(draft => string.Equals(draft.Key, key, StringComparison.Ordinal));

    private static CalendarStatus Status(bool isReviewed, bool isOfficial)
    {
        if (isReviewed)
            return CalendarStatus.Reviewed;

        return isOfficial ? CalendarStatus.Official : CalendarStatus.Provisional;
    }

    private static void Correct(Dictionary<string, HolidayDraft> holidays, ReviewedHoliday correction)
    {
        if (correction.Date is not { } date)
        {
            holidays.Remove(correction.Key);
            return;
        }

        if (holidays.TryGetValue(correction.Key, out var holiday))
        {
            var nominal = holiday.OriginalDate ?? holiday.Date;
            holidays[correction.Key] = holiday with
            {
                Date = date,
                OriginalDate = nominal == date ? null : nominal,
                Name = correction.Name ?? holiday.Name,
                Category = correction.Category ?? holiday.Category,
                IsProvisional = false,
            };
            return;
        }

        if (correction.Name is { } name && correction.Category is { } category)
            holidays[correction.Key] = new(
                correction.Key,
                date,
                null,
                name,
                category,
                null,
                null,
                IsProvisional: false
            );
    }
}
