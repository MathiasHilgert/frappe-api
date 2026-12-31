using System.Globalization;
using System.Text;

namespace Frappe.Platform.Domain;

/// <summary>What a person writes for others to read.</summary>
public static class WrittenText
{
    private const int NonJoiner = 0x200C;
    private const int Joiner = 0x200D;

    /// <summary>The first arrow. What is before, such as the sign of a mark, is in no emoji of several.</summary>
    private const int FirstPicture = 0x2190;

    /// <summary>
    /// How many characters it has, as the description of the API and the database count them. An emoji is one, and two of
    /// what a <see cref="string"/> counts.
    /// </summary>
    /// <param name="text">What was written.</param>
    public static int LengthOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.EnumerateRunes().Count();
    }

    /// <summary>
    /// Whether somebody sees something in it, and nothing is there that nobody sees: that hides what a text says, or turns
    /// around what comes after it. The marks that join letters and emojis stay where they change what is seen: between
    /// two Latin letters they are drawn as nothing, and two names would look the same.
    /// </summary>
    /// <param name="text">What was written.</param>
    /// <param name="hasLines">Whether it may have more than one line.</param>
    public static bool IsPlain(string text, bool hasLines = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        return !text.EnumerateRunes().Any(character => IsHidden(character, hasLines))
            && text.EnumerateRunes().Any(IsSeen)
            && JoinsOnlyWhatIsJoined(text);
    }

    /// <summary>
    /// Whether every character of an address is there to be seen. Nothing of an alphabet needs a blank in the middle of
    /// one, and it hides where the address goes.
    /// </summary>
    /// <param name="address">The address of a site, or of a mail.</param>
    public static bool IsAddress(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return !address
            .EnumerateRunes()
            .Any(character =>
                IsHidden(character, hasLines: false)
                || IsBlank(character)
                || Rune.GetUnicodeCategory(character) is UnicodeCategory.Format or UnicodeCategory.SpaceSeparator
            );
    }

    private static bool IsHidden(Rune character, bool hasLines) =>
        Rune.GetUnicodeCategory(character) switch
        {
            UnicodeCategory.Control => !hasLines || character.Value is not ('\n' or '\r' or '\t'),
            UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator => true,
            UnicodeCategory.Format => !IsJoiner(character),
            // Each font draws there what it wants, and most draw nothing.
            UnicodeCategory.PrivateUse => true,
            _ => character == Rune.ReplacementChar || IsNoCharacter(character),
        };

    private static bool IsJoiner(Rune character) => character.Value is NonJoiner or Joiner;

    /// <summary>Whether each mark that joins, or keeps apart, is next to something it does that to.</summary>
    private static bool JoinsOnlyWhatIsJoined(string text)
    {
        Rune[] characters = [.. text.EnumerateRunes()];
        return !characters
            .Index()
            .Any(one =>
                (one.Item.Value == Joiner && !JoinsSomething(characters, one.Index))
                || (one.Item.Value == NonJoiner && !KeepsSomethingApart(characters, one.Index))
            );
    }

    /// <summary>
    /// Between the pictures of one emoji; after a virama, or before the one of the next letter; and after a letter that
    /// would join the next one and has none, as the heh of a year of the Hegira.
    /// </summary>
    private static bool JoinsSomething(Rune[] characters, int index)
    {
        if (index == 0)
            return false;

        var before = characters[index - 1];
        if (IsPicture(before) || IsOfAPicture(before))
            return index + 1 < characters.Length
                && IsPicture(characters[index + 1])
                && (IsPicture(before) || (index > 1 && IsPicture(characters[index - 2])));

        if (JoinedScripts.IsVirama(before))
            return LetterFrom(characters, index, -1) is { } bare && JoinedScripts.IsOfTheScriptOf(before, bare);

        if (
            index + 2 < characters.Length
            && JoinedScripts.IsVirama(characters[index + 1])
            && JoinedScripts.IsOfTheScriptOf(characters[index + 1], before)
            && JoinedScripts.IsOfTheScriptOf(characters[index + 1], characters[index + 2])
        )
            return true;

        return LetterFrom(characters, index, -1) is { } letter
            && !JoinedScripts.IsJoiningByItself(letter)
            && JoinedScripts.JoinsTheNext(letter)
            && !(LetterFrom(characters, index, 1) is { } next && JoinedScripts.JoinsTheOneBefore(next));
    }

    /// <summary>Two letters that would be joined, or one that a virama would join to the next.</summary>
    private static bool KeepsSomethingApart(Rune[] characters, int index)
    {
        if (index == 0 || index + 1 == characters.Length)
            return false;

        var before = characters[index - 1];
        if (JoinedScripts.IsVirama(before))
            return JoinedScripts.IsOfTheScriptOf(before, characters[index + 1])
                && LetterFrom(characters, index, -1) is { } bare
                && JoinedScripts.IsOfTheScriptOf(before, bare);

        return LetterFrom(characters, index, -1) is { } letter
            && JoinedScripts.JoinsTheNext(letter)
            && LetterFrom(characters, index, 1) is { } next
            && JoinedScripts.JoinsTheOneBefore(next);
    }

    /// <summary>What is next on one side, past the marks that are on a letter. None at the end of the text.</summary>
    private static Rune? LetterFrom(Rune[] characters, int index, int step)
    {
        for (var next = index + step; next >= 0 && next < characters.Length; next += step)
        {
            if (
                Rune.GetUnicodeCategory(characters[next])
                is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark)
            )
                return characters[next];
        }

        return null;
    }

    /// <summary>
    /// What an emoji of several may be made of. The arrows of a head that nods are symbols of mathematics, and a code
    /// that is only free may be an emoji next year.
    /// </summary>
    private static bool IsPicture(Rune character) =>
        character.Value >= FirstPicture
        && Rune.GetUnicodeCategory(character)
            is UnicodeCategory.OtherSymbol
                or UnicodeCategory.MathSymbol
                or UnicodeCategory.OtherNotAssigned;

    /// <summary>
    /// What comes after an emoji and is part of it: the colour of a skin, and that it is drawn as one.
    /// </summary>
    private static bool IsOfAPicture(Rune character) => character.Value is 0xFE0F or (>= 0x1F3FB and <= 0x1F3FF);

    /// <summary>The codes Unicode promises to give to nobody. One that is only free may be an emoji next year.</summary>
    private static bool IsNoCharacter(Rune character) =>
        (character.Value & 0xFFFE) == 0xFFFE || character.Value is >= 0xFDD0 and <= 0xFDEF;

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
