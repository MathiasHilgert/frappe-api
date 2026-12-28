using Frappe.Platform.Primitives;

namespace Frappe.Media.Domain.Pictures;

/// <summary>The media type a client says a picture has. What the file really is, is known when it is opened.</summary>
internal sealed record PictureType
{
    public const string UnsupportedCode = "media.picture.unsupported_type";

    private static readonly string[] Supported = ["image/jpeg", "image/png", "image/webp"];

    private PictureType(string value) => Value = value;

    public string Value { get; }

    public static Result<PictureType> Create(string? value) =>
        Supported.Contains(value, StringComparer.Ordinal)
            ? new PictureType(value!)
            : Error.Validation(UnsupportedCode, $"A picture must be one of {string.Join(", ", Supported)}.");
}
