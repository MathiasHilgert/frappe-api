using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Addresses;

/// <summary>What someone typed to find an address. It is sent to a provider and kept nowhere.</summary>
internal readonly record struct AddressText(string Value) : IValueObject<string>
{
    /// <summary>Fewer letters than this suggest nothing useful, and cost a call.</summary>
    public const int MinLength = 3;

    public const int MaxLength = 200;

    public static Result<AddressText> Create(string? text)
    {
        var typed = text?.Trim() ?? string.Empty;
        return WrittenText.LengthOf(typed) is < MinLength or > MaxLength || typed.Any(char.IsControl)
            ? AddressErrors.TextInvalid
            : new AddressText(typed);
    }
}
