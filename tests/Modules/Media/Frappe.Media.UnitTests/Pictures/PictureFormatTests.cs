namespace Frappe.Media.UnitTests.Pictures;

public sealed class PictureFormatTests
{
    [Test]
    [Arguments("image/png", 1)]
    [Arguments("image/jpeg", 100)]
    [Arguments("image/webp", 50)]
    public async Task Picture_IsTaken(string contentType, long length)
    {
        var format = PictureFormat.Create(contentType, length, most: 100).Value;

        await Assert.That(format.ContentType).IsEqualTo(contentType);
        await Assert.That(format.Length).IsEqualTo(length);
    }

    [Test]
    [Arguments("image/PNG", 1, PictureFormat.UnsupportedTypeCode)]
    [Arguments(null, 1, PictureFormat.UnsupportedTypeCode)]
    [Arguments("image/png", 0, PictureFormat.LengthOutOfRangeCode)]
    [Arguments("image/png", 101, PictureFormat.LengthOutOfRangeCode)]
    public async Task AnythingElse_IsNot(string? contentType, long length, string code) =>
        await Assert.That(PictureFormat.Create(contentType, length, most: 100).Error.Code).IsEqualTo(code);
}
