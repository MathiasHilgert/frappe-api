using System.Globalization;
using System.Text;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>
/// The given or the family name of a person, as they write it. It is written in mails to an address nobody confirmed
/// yet, so it cannot hold a link: whoever registers somebody else would be choosing what we tell them.
/// </summary>
[Personal]
internal sealed record PersonName : IValueObject<string>
{
    public const int MaxLength = 80;
    public const string InvalidCode = "identity.person_name.invalid";

    private PersonName(string value) => Value = value;

    public string Value { get; }

    public static Result<PersonName> Create(string? value)
    {
        var name = value?.Trim() ?? string.Empty;
        return name.Length is > 0 and <= MaxLength && IsOfAPerson(name)
            ? new PersonName(name)
            : Error.Validation(InvalidCode, "A name has 1 to 80 characters, with no digits and nothing of an address.");
    }

    public static PersonName FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";

    // Many characters look like a digit or a dot and are another one. They are judged as what they look like, and the
    // name is kept as it was written.
    private static bool IsOfAPerson(string name)
    {
        if (name.EnumerateRunes().Contains(Rune.ReplacementChar))
            return false;

        var plain = name.Normalize(NormalizationForm.FormKC);
        return !name.Any(IsOfNoName) && !plain.Any(IsOfNoName) && !HoldsAnAddress(plain);
    }

    // Digits make a phone number. The marks that join letters are of some alphabets; the other characters nobody sees
    // are only good to hide an address.
    private static bool IsOfNoName(char character) =>
        char.IsControl(character)
        || char.IsDigit(character)
        || character is '/' or '\\' or ':' or '@' or '<' or '>' or '\u3002' or '\uFF0E' or '\uFF61'
        || char.GetUnicodeCategory(character) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
        || (char.GetUnicodeCategory(character) == UnicodeCategory.Format && character is not ('\u200C' or '\u200D'));

    /// <summary>
    /// A dot with a word after it, which is what a mail client turns into a link. <c>Ma. Laura</c> and <c>J.R.</c> are
    /// names: after the dot comes a space, or one letter alone.
    /// </summary>
    private static bool HoldsAnAddress(string name) => name.Split('.').Skip(1).Any(after => !EndsAWord(after));

    // What there is between a dot and the next one, or the end.
    private static bool EndsAWord(string after) =>
        after.Length == 0
        || after[0] is ' ' or '-'
        || (char.IsLetter(after[0]) && (after.Length == 1 || after[1] == ' '));
}
