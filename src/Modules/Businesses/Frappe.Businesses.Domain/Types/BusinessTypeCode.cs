using System.Text.RegularExpressions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Types;

/// <summary>What tells one type of business from another, such as <c>ice_cream_shop</c>. It never changes.</summary>
internal readonly partial record struct BusinessTypeCode(string Value) : IValueObject<string>
{
    public const int MaxLength = 40;
    public const string UnknownCode = "businesses.type.unknown";

    private static Error Unknown => Error.Validation(UnknownCode, "There is no such type of business.");

    /// <summary>Whether there is a type with that code, the catalogue says.</summary>
    public static Result<BusinessTypeCode> Create(string? value) =>
        value is not null && Shape().IsMatch(value) ? new BusinessTypeCode(value) : Unknown;

    [GeneratedRegex(
        @"^[a-z][a-z_]{0,39}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Shape();
}
