using System.Globalization;
using System.Text;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What a person writes for others to read.</summary>
internal static class WrittenText
{
    /// <summary>
    /// Whether it holds nothing that nobody sees: it hides what a text says, or turns around what comes after it. The
    /// marks that join letters and emojis are of some alphabets, and stay.
    /// </summary>
    /// <param name="text">What was written.</param>
    /// <param name="hasLines">Whether it may have more than one line.</param>
    public static bool IsPlain(string text, bool hasLines = false) =>
        !text.EnumerateRunes().Contains(Rune.ReplacementChar) && !text.Any(character => IsHidden(character, hasLines));

    private static bool IsHidden(char character, bool hasLines) =>
        char.GetUnicodeCategory(character) switch
        {
            UnicodeCategory.Control => !hasLines || character is not ('\n' or '\r' or '\t'),
            UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator => true,
            UnicodeCategory.Format => character is not ('\u200C' or '\u200D'),
            _ => false,
        };
}
