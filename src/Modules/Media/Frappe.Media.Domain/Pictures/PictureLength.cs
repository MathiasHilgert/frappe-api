using Frappe.Platform.Primitives;

namespace Frappe.Media.Domain.Pictures;

/// <summary>The exact size of a picture, in bytes, as a client says it. The store takes no other.</summary>
internal sealed record PictureLength
{
    public const string OutOfRangeCode = "media.picture.length_out_of_range";

    private PictureLength(long value) => Value = value;

    public long Value { get; }

    /// <summary>The length, when the picture is neither empty nor larger than one may be here.</summary>
    /// <param name="value">What the client says.</param>
    /// <param name="most">The most bytes a picture may have here.</param>
    public static Result<PictureLength> Create(long value, long most) =>
        value > 0 && value <= most
            ? new PictureLength(value)
            : Error.Validation(OutOfRangeCode, $"A picture must have between 1 and {most} bytes.");
}
