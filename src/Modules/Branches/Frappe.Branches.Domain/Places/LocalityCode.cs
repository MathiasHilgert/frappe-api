using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Places;

/// <summary>The city or the town a branch is in, by its code in the module Geo, as <c>AR-02000010</c>.</summary>
internal readonly record struct LocalityCode(string Value) : IValueObject<string>
{
    public const int MaxLength = 40;
    public const string UnknownCode = "branches.locality.unknown";

    public static Error Unknown => Error.Validation(UnknownCode, "There is no such city or town.");

    /// <summary>Whether there is one with that code, Geo says.</summary>
    public static Result<LocalityCode> Create(string? value) =>
        value?.Length is > 0 and <= MaxLength && value.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '-')
            ? new LocalityCode(value)
            : Unknown;
}
