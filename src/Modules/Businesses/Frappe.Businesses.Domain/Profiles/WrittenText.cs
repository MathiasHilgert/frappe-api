using System.Globalization;
using System.Text;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What a person writes for others to read.</summary>
internal static class WrittenText
{
    /// <summary>
    /// Whether somebody sees something in it, and nothing is there that nobody sees: that hides what a text says, or turns
    /// around what comes after it. The marks that join letters and emojis are of some alphabets, and stay.
    /// </summary>
    /// <param name="text">What was written.</param>
    /// <param name="hasLines">Whether it may have more than one line.</param>
    public static bool IsPlain(string text, bool hasLines = false) =>
        !text.EnumerateRunes().Any(character => IsHidden(character, hasLines)) && text.EnumerateRunes().Any(IsSeen);

    /// <summary>
    /// Whether every character of an address is there to be seen. Nothing of an alphabet needs a blank in the middle of
    /// one, and it hides where the address goes.
    /// </summary>
    /// <param name="address">The address of a site, or of a mail.</param>
    public static bool IsAddress(string address) =>
        !address
            .EnumerateRunes()
            .Any(character =>
                IsHidden(character, hasLines: false)
                || IsBlank(character)
                || Rune.GetUnicodeCategory(character) is UnicodeCategory.Format or UnicodeCategory.SpaceSeparator
            );

    private static bool IsHidden(Rune character, bool hasLines) =>
        Rune.GetUnicodeCategory(character) switch
        {
            UnicodeCategory.Control => !hasLines || character.Value is not ('\n' or '\r' or '\t'),
            UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator => true,
            UnicodeCategory.Format => character.Value is not ('\u200C' or '\u200D'),
            _ => character == Rune.ReplacementChar,
        };

    /// <summary>Whether it is something to look at on its own: a mark needs a letter to be on.</summary>
    private static bool IsSeen(Rune character) =>
        !IsBlank(character)
        && Rune.GetUnicodeCategory(character)
            is not (
                UnicodeCategory.Control
                or UnicodeCategory.Format
                or UnicodeCategory.SpaceSeparator
                or UnicodeCategory.NonSpacingMark
                or UnicodeCategory.EnclosingMark
            );

    /// <summary>What Unicode counts as a letter, a mark or a symbol and is drawn as nothing.</summary>
    private static bool IsBlank(Rune character) =>
        character.Value
            is 0x034F
                or 0x115F
                or 0x1160
                or 0x17B4
                or 0x17B5
                or (>= 0x180B and <= 0x180F)
                or 0x2800
                or 0x3164
                or (>= 0xFE00 and <= 0xFE0F)
                or 0xFFA0
                or (>= 0xE0100 and <= 0xE01EF);
}
