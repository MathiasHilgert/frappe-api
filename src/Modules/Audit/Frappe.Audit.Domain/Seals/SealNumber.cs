using System.Globalization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Domain.Seals;

/// <summary>Which seal, counting from one.</summary>
internal readonly record struct SealNumber(long Value) : IValueObject<long>
{
    public const string InvalidCode = "audit.seal_number.invalid";

    /// <summary>One that may be left out.</summary>
    public static Result<SealNumber?> Optional(string? text)
    {
        if (text is null)
            return Result.Of<SealNumber?>(null);

        var isNumber = long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number);
        return isNumber && number > 0
            ? Result.Of<SealNumber?>(new SealNumber(number))
            : Error.Validation(InvalidCode, "It is the number of a seal, from 1 on.");
    }
}
