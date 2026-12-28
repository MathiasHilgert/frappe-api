using Frappe.Platform.Primitives;

namespace Frappe.Media.Domain.Pictures;

/// <summary>What may be uploaded. It is what a client says: what the file really is, is known when it is opened.</summary>
internal sealed record PictureFormat
{
    public const string UnsupportedTypeCode = "media.picture.unsupported_type";
    public const string LengthOutOfRangeCode = "media.picture.length_out_of_range";

    private static readonly string[] Types = ["image/jpeg", "image/png", "image/webp"];

    private PictureFormat(string contentType, long length)
    {
        ContentType = contentType;
        Length = length;
    }

    public string ContentType { get; }

    /// <summary>Its exact size in bytes.</summary>
    public long Length { get; }

    public static Result<PictureFormat> Create(string? contentType, long length, long most)
    {
        if (!Types.Contains(contentType, StringComparer.Ordinal))
            return Error.Validation(UnsupportedTypeCode, $"A picture must be one of {string.Join(", ", Types)}.");

        return length > 0 && length <= most
            ? new PictureFormat(contentType!, length)
            : Error.Validation(LengthOutOfRangeCode, $"A picture must have between 1 and {most} bytes.");
    }
}
