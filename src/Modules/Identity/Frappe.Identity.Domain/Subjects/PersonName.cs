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
        return name.Length is > 0 and <= MaxLength && !name.Any(IsOfNoName) && !HoldsAnAddress(name)
            ? new PersonName(name)
            : Error.Validation(InvalidCode, "A name has 1 to 80 characters, and holds no address nor symbol of one.");
    }

    public static PersonName FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";

    private static bool IsOfNoName(char character) =>
        char.IsControl(character) || character is '/' or '\\' or ':' or '@' or '<' or '>';

    /// <summary>
    /// A dot with two letters after it, which is what a mail client turns into a link; <c>J.R.</c> is a name.
    /// </summary>
    private static bool HoldsAnAddress(string name)
    {
        for (var index = 1; index < name.Length - 2; index++)
        {
            if (name[index] == '.' && char.IsLetter(name[index + 1]) && char.IsLetter(name[index + 2]))
                return true;
        }

        return false;
    }
}
