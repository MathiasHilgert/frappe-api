using Frappe.Geo.Domain.Addresses;

namespace Frappe.Geo.UnitTests.Addresses;

public sealed class AddressValueTests
{
    [Test]
    [Arguments(2, false)]
    [Arguments(3, true)]
    [Arguments(200, true)]
    [Arguments(201, false)]
    public async Task Text_HasThreeToTwoHundredCharacters(int length, bool isValid)
    {
        var text = AddressText.Create(new string('a', length));

        await Assert.That(text.IsSuccess).IsEqualTo(isValid);
        if (!isValid)
            await Assert.That(text.Error.Code).IsEqualTo(AddressErrors.TextInvalidCode);
    }

    [Test]
    public async Task Text_IsTrimmed_AndTakesNoControlCharacter_AndNoNothing()
    {
        await Assert.That(AddressText.Create("  Av Corrientes 1234 ").Value.Value).IsEqualTo("Av Corrientes 1234");
        await Assert.That(AddressText.Create("  ab  ").IsFailure).IsTrue();
        await Assert.That(AddressText.Create("Av\u0007Corrientes").IsFailure).IsTrue();
        await Assert.That(AddressText.Create(null).IsFailure).IsTrue();
    }

    [Test]
    [Arguments(null, true)]
    [Arguments("", true)]
    [Arguments("form-1_A", true)]
    [Arguments("form 1", false)]
    [Arguments("form.1", false)]
    [Arguments("fórm", false)]
    public async Task Session_IsOptional_AndMadeOfLettersDigitsHyphensAndUnderscores(string? session, bool isValid)
    {
        var made = AddressSession.Create(session);

        await Assert.That(made.IsSuccess).IsEqualTo(isValid);
        if (isValid)
            await Assert.That(made.Value?.Value).IsEqualTo(string.IsNullOrEmpty(session) ? null : session);
        else
            await Assert.That(made.Error.Code).IsEqualTo(AddressErrors.SessionInvalidCode);
    }

    [Test]
    public async Task Session_IsAsLongAsTheStrictestProviderTakes()
    {
        await Assert.That(AddressSession.Create(new string('a', 36)).IsSuccess).IsTrue();
        await Assert.That(AddressSession.Create(new string('a', 37)).IsFailure).IsTrue();
    }

    [Test]
    [Arguments("google:ChIJ", true)]
    [Arguments("georef:a:b", true)]
    [Arguments("google", false)]
    [Arguments(":ChIJ", false)]
    [Arguments("google:", false)]
    [Arguments(null, false)]
    public async Task SuggestionId_IsAProvider_AColon_AndItsReference(string? text, bool isValid)
    {
        var id = SuggestionId.Create(text);

        await Assert.That(id.IsSuccess).IsEqualTo(isValid);
        if (!isValid)
            await Assert.That(id.Error.Code).IsEqualTo(AddressErrors.SuggestionInvalidCode);
    }

    [Test]
    public async Task SuggestionId_SplitsAtItsFirstColon_AndIsBounded()
    {
        var id = SuggestionId.Create("georef:a:b").Value;

        await Assert.That(id.Provider).IsEqualTo("georef");
        await Assert.That(id.Reference).IsEqualTo("a:b");
        await Assert.That(SuggestionId.Of("google", "ChIJ").Value).IsEqualTo("google:ChIJ");
        await Assert.That(SuggestionId.Create("g:" + new string('a', 998)).IsSuccess).IsTrue();
        await Assert.That(SuggestionId.Create("g:" + new string('a', 999)).IsFailure).IsTrue();
        await Assert.That(SuggestionId.Create("g:a\nb").IsFailure).IsTrue();
    }

    [Test]
    [Arguments("ar", true)]
    [Arguments("AR", true)]
    [Arguments("ARG", false)]
    [Arguments("A", false)]
    [Arguments("A1", false)]
    [Arguments(null, false)]
    public async Task Country_IsTwoLetters_StoredInCapitals(string? country, bool isValid)
    {
        var code = AddressCountry.Create(country);

        await Assert.That(code.IsSuccess).IsEqualTo(isValid);
        if (isValid)
            await Assert.That(code.Value.Value).IsEqualTo("AR");
        else
            await Assert.That(code.Error.Code).IsEqualTo(AddressErrors.CountryInvalidCode);
    }
}
