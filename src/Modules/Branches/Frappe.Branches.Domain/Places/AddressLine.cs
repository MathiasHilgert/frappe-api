using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Places;

/// <summary>A piece of an address, as somebody writes it: one line that others can read.</summary>
internal static class AddressLine
{
    public const string InvalidCode = "branches.address.invalid";

    public const int MaxStreet = 120;
    public const int MaxNumber = 20;
    public const int MaxPostalCode = 12;
    public const int MaxUnit = 20;
    public const int MaxFloor = 20;
    public const int MaxInsideOf = 80;

    /// <summary>What was written, without the spaces around it.</summary>
    /// <param name="value">What was written.</param>
    /// <param name="max">How many characters it may have.</param>
    public static Result<string> Create(string? value, int max)
    {
        var text = value?.Trim() ?? string.Empty;
        return WrittenText.LengthOf(text) <= max && WrittenText.IsPlain(text)
            ? text
            : Error.Validation(InvalidCode, $"It has from 1 to {max} characters, all of them to be read.");
    }
}
