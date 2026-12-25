using Frappe.Platform.Primitives;

namespace Frappe.Translations.Domain.Texts;

/// <summary>
/// What a text is and what surrounds it. Without it "Entrada" is a door as much as a first course, so nothing is
/// translated without one.
/// </summary>
internal sealed record TextContext
{
    public const int MaxLength = 300;
    public const int MostSurrounding = 10;
    public const string KindBlankCode = "translations.text_context.kind_blank";
    public const string SurroundingMissingCode = "translations.text_context.surrounding_missing";
    public const string TooLongCode = "translations.text_context.too_long";

    private TextContext(string kind, IReadOnlyList<string> surrounding)
    {
        Kind = kind;
        Surrounding = surrounding;
    }

    /// <summary>What the text is: the name of a dish.</summary>
    public string Kind { get; }

    /// <summary>What a person would see around it: its category, the kind of restaurant.</summary>
    public IReadOnlyList<string> Surrounding { get; }

    public static Result<TextContext> Create(string? kind, IReadOnlyList<string>? surrounding)
    {
        if (string.IsNullOrWhiteSpace(kind))
            return Error.Validation(KindBlankCode, "A text says what it is.");

        string[] around =
        [
            .. (surrounding ?? []).Where(one => !string.IsNullOrWhiteSpace(one)).Select(one => one.Trim()),
        ];
        if (around.Length == 0)
            return Error.Validation(SurroundingMissingCode, "A text says what surrounds it.");

        var trimmed = kind.Trim();
        if (around.Length > MostSurrounding || trimmed.Length > MaxLength || around.Any(one => one.Length > MaxLength))
            return Error.Validation(
                TooLongCode,
                $"A context has up to {MostSurrounding} things around the text, of up to {MaxLength} characters each."
            );

        return new TextContext(trimmed, around);
    }

    public static TextContext FromStorage(string kind, IReadOnlyList<string> surrounding) => new(kind, surrounding);

    public bool Equals(TextContext? other) =>
        other is not null
        && string.Equals(other.Kind, Kind, StringComparison.Ordinal)
        && other.Surrounding.SequenceEqual(Surrounding, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Kind, StringComparer.Ordinal);
        foreach (var one in Surrounding)
            hash.Add(one, StringComparer.Ordinal);

        return hash.ToHashCode();
    }
}
