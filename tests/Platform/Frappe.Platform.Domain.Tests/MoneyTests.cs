namespace Frappe.Platform.Domain.Tests;

public sealed class MoneyTests
{
    [Test]
    public async Task Create_WithIsoCurrency_ReturnsMoney()
    {
        var result = Money.Create(12.50m, "ARS");

        var money = result.Value;

        await Assert.That(money.Amount).IsEqualTo(12.50m);
        await Assert.That(money.Currency).IsEqualTo("ARS");
    }

    [Test]
    [Arguments("")]
    [Arguments("ar")]
    [Arguments("ars")]
    [Arguments("ARSS")]
    [Arguments("A1S")]
    public async Task Create_WithInvalidCurrency_ReturnsValidationError(string currency)
    {
        var result = Money.Create(1m, currency);

        var error = result.Error;

        await Assert.That(error.Code).IsEqualTo(Money.CurrencyInvalidCode);
    }

    [Test]
    public async Task FromStorage_WithAnyValue_SkipsValidation()
    {
        var money = Money.FromStorage(1m, "legacy");

        var currency = money.Currency;

        await Assert.That(currency).IsEqualTo("legacy");
    }

    [Test]
    public async Task Equals_SameAmountAndCurrency_IsEqual()
    {
        var first = Money.Create(5m, "USD").Value;

        var second = Money.Create(5m, "USD").Value;

        await Assert.That(first).IsEqualTo(second);
    }
}
