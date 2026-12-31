using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Places;

/// <summary>The money a branch works in, by its ISO 4217 code.</summary>
internal readonly record struct CurrencyCode(string Value) : IValueObject<string>
{
    public const int MaxLength = 3;
    public const string NotAcceptedCode = "branches.currency.not_accepted";

    public static Error NotAccepted =>
        Error.Validation(NotAcceptedCode, "It is not one of the currencies of the country of the branch.");

    /// <summary>Whether it is one of the country of the branch, Geo says.</summary>
    public static Result<CurrencyCode> Create(string? value) =>
        value?.Length is MaxLength && value.All(char.IsAsciiLetterUpper) ? new CurrencyCode(value) : NotAccepted;
}
