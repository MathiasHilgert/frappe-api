using Frappe.Platform.Primitives;

namespace Frappe.Platform.Domain;

/// <summary>A decimal amount in one ISO 4217 currency. Arithmetic rules are decided by the first module that needs them.</summary>
public sealed record Money
{
    public const int CurrencyLength = 3;
    public const string CurrencyInvalidCode = "platform.money.currency_invalid";

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>The ISO 4217 alphabetic code, three upper-case letters.</summary>
    public string Currency { get; }

    public static Result<Money> Create(decimal amount, string currency) =>
        currency is { Length: CurrencyLength } && currency.All(char.IsAsciiLetterUpper)
            ? new Money(amount, currency)
            : Error.Validation(CurrencyInvalidCode, "Currency must be a three-letter upper-case ISO 4217 code.");

    public static Money FromStorage(decimal amount, string currency) => new(amount, currency);
}
