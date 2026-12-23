using System.Globalization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Domain.Inspections;

/// <summary>How many entries are shown at once.</summary>
internal sealed record TrailSize : IValueObject<int>
{
    public const int Max = 1000;
    public const string InvalidCode = "audit.trail_size.invalid";

    private TrailSize(int value) => Value = value;

    public static TrailSize Usual { get; } = new(100);

    public int Value { get; }

    /// <summary>The usual one when it is not said.</summary>
    public static Result<TrailSize> Create(string? text)
    {
        if (text is null)
            return Usual;

        var isNumber = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size);
        return isNumber && size is > 0 and <= Max
            ? new TrailSize(size)
            : Error.Validation(InvalidCode, $"It is a number from 1 to {Max}.");
    }

    public static TrailSize FromStorage(int value) => new(value);
}
