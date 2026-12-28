namespace Frappe.Media.UnitTests.Pictures;

public sealed class PictureUseTests
{
    [Test]
    [Arguments("menus.dish_photo")]
    [Arguments("menus.dish_photo:0199-aZ")]
    public async Task Use_StartsWithItsModule_AndMaySayWhichOne(string value)
    {
        var use = PictureUse.Create(value).Value;

        await Assert.That(use.Value).IsEqualTo(value);
        await Assert.That(use.Kind).IsEqualTo("menus.dish_photo");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("logo")]
    [Arguments("businesses.")]
    [Arguments("menus.dish_photo:")]
    [Arguments("menus.dish_photo:7:8")]
    [Arguments("Businesses.logo")]
    [Arguments("businesses.logo\n")]
    public async Task AnythingElse_IsNone(string? use) =>
        await Assert.That(PictureUse.Create(use).Error.Code).IsEqualTo(PictureUse.InvalidCode);

    [Test]
    [Arguments(PictureUse.MaxLength, true)]
    [Arguments(PictureUse.MaxLength + 1, false)]
    public async Task Use_IsShort(int length, bool isTaken) =>
        await Assert.That(PictureUse.Create("a.".PadRight(length, 'b')).IsSuccess).IsEqualTo(isTaken);
}
