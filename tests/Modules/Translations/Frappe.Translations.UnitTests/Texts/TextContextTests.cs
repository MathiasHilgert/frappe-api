namespace Frappe.Translations.UnitTests.Texts;

public sealed class TextContextTests
{
    [Test]
    [Arguments(null, "Categoría: Entradas", TextContext.KindBlankCode)]
    [Arguments(" ", "Categoría: Entradas", TextContext.KindBlankCode)]
    [Arguments("Nombre de un plato", null, TextContext.SurroundingMissingCode)]
    [Arguments("Nombre de un plato", " ", TextContext.SurroundingMissingCode)]
    public async Task Text_ThatDoesNotSayWhatItIsAndWhatSurroundsIt_IsRefused(string? kind, string? around, string code)
    {
        var result = TextContext.Create(kind, around is null ? null : [around]);

        await Assert.That(result.Error.Code).IsEqualTo(code);
    }

    [Test]
    public async Task Context_TakesAsMuchAsItsLimits_AndNoMore()
    {
        var longest = new string('x', TextContext.MaxLength);
        string[] most = [.. Enumerable.Repeat(longest, TextContext.MostSurrounding)];

        await Assert.That(TextContext.Create(longest, most).IsSuccess).IsTrue();
        await Assert.That(TextContext.Create(longest + "x", most).Error.Code).IsEqualTo(TextContext.TooLongCode);
        await Assert.That(TextContext.Create("x", [longest + "x"]).Error.Code).IsEqualTo(TextContext.TooLongCode);
        await Assert.That(TextContext.Create("x", [.. most, "x"]).Error.Code).IsEqualTo(TextContext.TooLongCode);
    }

    [Test]
    public async Task Context_IsTheSame_WhenItSaysTheSame()
    {
        var one = TextContext.Create(" Nombre de un plato ", ["Categoría: Entradas ", " "]).Value;

        await Assert.That(one).IsEqualTo(TextFixtures.Dish());
        await Assert.That(one.GetHashCode()).IsEqualTo(TextFixtures.Dish().GetHashCode());
        await Assert.That(one).IsNotEqualTo(TextFixtures.Dish("Postres"));
        await Assert.That(one).IsNotEqualTo(TextContext.Create("Una bebida", one.Surrounding).Value);
    }
}
