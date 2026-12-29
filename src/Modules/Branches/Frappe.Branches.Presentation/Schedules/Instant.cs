using System.Globalization;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>
/// An instant as a client writes it: <c>2026-12-29T17:00:00-03:00</c>. JSON would take one with no offset as of the clock of
/// the server, which is of no branch.
/// </summary>
internal sealed record Instant
{
    /// <summary>What the document says of it.</summary>
    public const string Format = "date-time";

    private static readonly string[] Formats =
    [
        "yyyy-MM-dd'T'HH:mmK",
        "yyyy-MM-dd'T'HH:mm:ssK",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
    ];

    private Instant(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static Result<Instant> Create(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var isRead = DateTimeOffset.TryParseExact(
            text,
            Formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var instant
        );
        return isRead && HasOffset(text) ? new Instant(instant) : TimetableErrors.InstantInvalid;
    }

    /// <summary>When a change of the moment ends, as a client says it.</summary>
    public static Result<LiveEnd> ReadEnd(int? minutes, string? until, bool restOfDay)
    {
        if (until is null)
            return LiveEnd.Create(minutes, until: null, restOfDay);

        var instant = Create(until);
        return instant.IsSuccess ? LiveEnd.Create(minutes, instant.Value.Value, restOfDay) : instant.Error;
    }

    private static bool HasOffset(string text) => text[^1] is 'Z' || text[^6] is '+' or '-';
}
