using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Addresses;

/// <summary>
/// The id of a suggestion: the provider that gave it, a colon, and that provider's reference. A suggestion is
/// resolved by the provider it came from: what one provider calls a place means nothing to another.
/// </summary>
internal readonly record struct SuggestionId(string Value) : IValueObject<string>
{
    /// <summary>The shortest id there can be: a letter, the colon and a letter.</summary>
    public const int MinLength = 3;

    /// <summary>The longest id taken: a reference of a provider is a few hundred characters at most.</summary>
    public const int MaxLength = 1000;

    private const char Separator = ':';

    /// <summary>The provider's name.</summary>
    public string Provider => Value[..Value.IndexOf(Separator, StringComparison.Ordinal)];

    /// <summary>The provider's reference.</summary>
    public string Reference => Value[(Value.IndexOf(Separator, StringComparison.Ordinal) + 1)..];

    public static SuggestionId Of(string provider, string reference) => new($"{provider}{Separator}{reference}");

    public static Result<SuggestionId> Create(string? text)
    {
        if (text is null || text.Length is < MinLength or > MaxLength || text.Any(char.IsControl))
            return AddressErrors.SuggestionInvalid;

        var at = text.IndexOf(Separator, StringComparison.Ordinal);
        return at <= 0 || at == text.Length - 1 ? AddressErrors.SuggestionInvalid : new SuggestionId(text);
    }
}
