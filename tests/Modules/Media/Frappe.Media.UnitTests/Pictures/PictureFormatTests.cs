namespace Frappe.Media.UnitTests.Pictures;

public sealed class PictureFormatTests
{
    [Test]
    [Arguments("image/png")]
    [Arguments("image/jpeg")]
    [Arguments("image/webp")]
    public async Task Type_IsTaken(string type) =>
        await Assert.That(PictureType.Create(type).Value.Value).IsEqualTo(type);

    [Test]
    [Arguments("image/PNG")]
    [Arguments("image/gif")]
    [Arguments(null)]
    public async Task AnyOtherType_IsNot(string? type) =>
        await Assert.That(PictureType.Create(type).Error.Code).IsEqualTo(PictureType.UnsupportedCode);

    [Test]
    [Arguments(1)]
    [Arguments(100)]
    public async Task Length_IsTaken(long length) =>
        await Assert.That(PictureLength.Create(length, most: 100).Value.Value).IsEqualTo(length);

    [Test]
    [Arguments(-1)]
    [Arguments(0)]
    [Arguments(101)]
    public async Task AnyOtherLength_IsNot(long length) =>
        await Assert.That(PictureLength.Create(length, most: 100).Error.Code).IsEqualTo(PictureLength.OutOfRangeCode);
}
