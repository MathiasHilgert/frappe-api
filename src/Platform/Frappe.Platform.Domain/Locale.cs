using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Domain;

/// <summary>
/// A language a person reads, as a BCP-47 tag: <c>es</c>, <c>es-AR</c>, <c>zh-Hant-TW</c>. Tags are written one
/// way only, whatever case they arrived in, so equal locales are equal strings.
/// </summary>
public sealed record Locale : IValueObject<string>
{
    public const int MaxLength = 35;
    public const string InvalidCode = "platform.locale.invalid";

    private const int MaxSubtagLength = 8;

    private Locale(string value) => Value = value;

    public string Value { get; }

    /// <summary>The language alone: <c>es</c> for <c>es-AR</c>.</summary>
    public string Language => Value.Split('-')[0];

    /// <summary>The same locale without its last subtag, or <see langword="null"/> for a language alone.</summary>
    public Locale? Parent =>
        Value.LastIndexOf('-', StringComparison.Ordinal) is var last and > 0
            // A single-character subtag introduces what follows it, so it never ends a tag (RFC 4647).
            ? new Locale(last > 2 && Value[last - 2] == '-' ? Value[..(last - 2)] : Value[..last])
            : null;

    public static Result<Locale> Create(string? value) =>
        TryCreate(value, out var locale)
            ? locale
            : Error.Validation(InvalidCode, "The locale must be a BCP-47 tag, such as 'es' or 'es-AR'.");

    public static bool TryCreate(string? value, [NotNullWhen(true)] out Locale? locale)
    {
        locale = null;
        if (value is null || value.Length is < 2 or > MaxLength)
            return false;

        var subtags = value.Split('-');
        if (
            subtags[0] is not { Length: 2 or 3 } language
            || !language.All(char.IsAsciiLetter)
            || !subtags.All(subtag =>
                subtag is { Length: > 0 and <= MaxSubtagLength } && subtag.All(char.IsAsciiLetterOrDigit)
            )
            || subtags[^1].Length == 1
        )
            return false;

        locale = new Locale(string.Join('-', subtags.Select(Normalize)));
        return true;
    }

    public static Locale FromStorage(string value) => new(value);

    public override string ToString() => Value;

    /// <summary>The case RFC 5646 recommends: <c>zh-Hant-TW</c>.</summary>
    private static string Normalize(string subtag, int index) =>
        subtag.Length switch
        {
            2 when index > 0 => subtag.ToUpperInvariant(),
            4 when index > 0 && subtag.All(char.IsAsciiLetter) => char.ToUpperInvariant(subtag[0]) + Lower(subtag[1..]),
            _ => Lower(subtag),
        };

    private static string Lower(string text) => string.Concat(text.Select(char.ToLowerInvariant));
}
