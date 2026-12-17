using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Widgets;

/// <summary>What may be uploaded as the photo of a widget.</summary>
internal sealed record PhotoFormat
{
    public const long MaxLength = 5 * 1024 * 1024;
    public const string UnsupportedTypeCode = "widgets.photo.unsupported_type";
    public const string LengthOutOfRangeCode = "widgets.photo.length_out_of_range";

    private static readonly string[] Types = ["image/jpeg", "image/png", "image/webp"];

    private PhotoFormat(string contentType, long length)
    {
        ContentType = contentType;
        Length = length;
    }

    public string ContentType { get; }

    public long Length { get; }

    public static Result<PhotoFormat> Create(string? contentType, long length)
    {
        if (!Types.Contains(contentType, StringComparer.Ordinal))
            return Error.Validation(UnsupportedTypeCode, $"A photo must be one of {string.Join(", ", Types)}.");

        return length is > 0 and <= MaxLength
            ? new PhotoFormat(contentType!, length)
            : Error.Validation(LengthOutOfRangeCode, $"A photo must have between 1 and {MaxLength} bytes.");
    }
}
