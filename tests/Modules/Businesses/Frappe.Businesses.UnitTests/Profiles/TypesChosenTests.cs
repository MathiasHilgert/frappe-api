using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;

namespace Frappe.Businesses.UnitTests.Profiles;

public sealed class TypesChosenTests
{
    [Test]
    public async Task Business_IsOneTypeAboveAll_AndUpToTwoMore()
    {
        var chosen = BusinessBuilder.Types("restaurant", "bar", "cafe");

        await Assert.That(chosen.Main.Value).IsEqualTo("restaurant");
        await Assert.That(string.Join(',', chosen.Others.Select(type => type.Value))).IsEqualTo("bar,cafe");
    }

    [Test]
    [Arguments("bar,cafe,bakery", TypesChosen.TooManyCode)]
    [Arguments("bar,bar", TypesChosen.RepeatedCode)]
    [Arguments("restaurant", TypesChosen.RepeatedCode)]
    public async Task MoreOrTheSameTwice_IsRefused(string others, string code)
    {
        var chosen = TypesChosen.Create(
            BusinessBuilder.Type("restaurant"),
            [.. others.Split(',').Select(BusinessBuilder.Type)]
        );

        await Assert.That(chosen.Error.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("Bar")]
    [Arguments("ice cream")]
    [Arguments("_bar")]
    [Arguments("bar\n")]
    public async Task WhatIsNoCode_IsNoType(string? code) =>
        await Assert.That(BusinessTypeCode.Create(code).Error.Code).IsEqualTo(BusinessTypeCode.UnknownCode);

    [Test]
    public async Task TypesNobodyOffers_AreToldEachByItsField()
    {
        var chosen = BusinessBuilder.Types("spaceship", "bar", "submarine");

        var error = ProfileErrors.UnknownTypes(chosen.Main, chosen.Others, code => code.Value is "bar");

        await Assert
            .That(error!.FieldErrors.Select(field => field.Field))
            .IsEquivalentTo(["mainType", "otherTypes[1]"]);
        await Assert.That(ProfileErrors.UnknownTypes(chosen.Main, chosen.Others, _ => true)).IsNull();
    }
}
