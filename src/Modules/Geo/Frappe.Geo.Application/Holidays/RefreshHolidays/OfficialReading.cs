using System.Globalization;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

/// <summary>
/// Turns the official file into the holidays of a year. A file of another year, or with a line that cannot be read,
/// is not used at all.
/// </summary>
internal static class OfficialReading
{
    public const string UnreadableCode = "geo.holidays.official_file_unreadable";

    /// <summary>The longest name a line may give a holiday; a longer one is not a holiday's name.</summary>
    public const int LongestName = 200;

    // Longer than any type a country's file maps; a longer one is not repeated in the error.
    private const int LongestType = 40;

    public static Result<OfficialEdition> Read(HolidayBook book, int year, OfficialFile file)
    {
        if (!string.Equals(file.Coverage, year.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            return Unreadable(file, $"it covers {file.Coverage ?? "no year"}, not {year}.");

        if (
            LocalizedText
                .Create(new Dictionary<string, string>(StringComparer.Ordinal) { [file.Language] = "-" })
                .IsFailure
        )
            return Unreadable(file, "its language is not a language tag.");

        List<OfficialEntry> entries = [];
        foreach (var line in file.Lines)
        {
            if (line.Date is not { } date || string.IsNullOrWhiteSpace(line.Name))
                return Unreadable(file, "a line has no date or no name.");

            if (line.Name.Length > LongestName)
                return Unreadable(file, $"a line has a name longer than {LongestName} characters.");

            if (line.Type is { Length: > LongestType })
                return Unreadable(file, $"a line has a type longer than {LongestType} characters.");

            if (line.Type is null || !book.OfficialTypes.TryGetValue(line.Type, out var category))
                return Unreadable(file, $"the type '{line.Type}' is not one the holidays file knows.");

            // A file lists the first day of the next year too; it belongs to the next file.
            if (date.Year == year)
                entries.Add(new(date, line.Name, category));
        }

        return entries.Count == 0
            ? Unreadable(file, "it lists no holiday of its year.")
            : new OfficialEdition(year, file.Source, file.Version, file.Language, entries);
    }

    public static Error Unreadable(string source, string? version, string problem)
    {
        var file = version is null ? source : $"{source} ({version})";
        return Error.Conflict(UnreadableCode, $"The official file {file} was not used: {problem}");
    }

    private static Error Unreadable(OfficialFile file, string problem) =>
        Unreadable(file.Source, file.Version, problem);
}
