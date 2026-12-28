using System.Text.RegularExpressions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Domain.Pictures;

/// <summary>
/// What a picture is used for, starting with the module: <c>businesses.logo</c>. Where a business has many of them it says
/// which one too: <c>widgets.photo:7</c>.
/// </summary>
internal sealed partial record PictureUse : IValueObject<string>
{
    public const int MaxLength = 100;
    public const string InvalidCode = "media.picture.use_invalid";

    private PictureUse(string value) => Value = value;

    public string Value { get; }

    /// <summary>What it is for without which one: <c>widgets.photo</c>. There are few of them.</summary>
    public string Kind => Value.Split(':')[0];

    public static Result<PictureUse> Create(string? value) =>
        value is { Length: <= MaxLength } && Words().IsMatch(value)
            ? new PictureUse(value)
            : Error.Validation(InvalidCode, "A use starts with the module that has it, as in 'businesses.logo'.");

    public static PictureUse FromStorage(string value) => new(value);

    [GeneratedRegex(
        @"^[a-z][a-z_]*(\.[a-z][a-z_]*)+(:[A-Za-z0-9-]+)?\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Words();
}
