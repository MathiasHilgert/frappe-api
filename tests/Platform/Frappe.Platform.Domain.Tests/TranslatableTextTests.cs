namespace Frappe.Platform.Domain.Tests;

public sealed class TranslatableTextTests
{
    [Test]
    public async Task Create_TrimsWhatSurroundsTheText()
    {
        await Assert.That(TranslatableText.Create("  House starter ").Value.Value).IsEqualTo("House starter");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("  ")]
    public async Task Create_WithNoText_ReturnsBlank(string? value)
    {
        await Assert.That(TranslatableText.Create(value).Error.Code).IsEqualTo(TranslatableText.BlankCode);
    }

    [Test]
    public async Task Create_TakesAsMuchAsItsLimit_AndNoMore()
    {
        var most = TranslatableText.Create(new string('x', TranslatableText.MaxLength));
        var tooMuch = TranslatableText.Create(new string('x', TranslatableText.MaxLength + 1));

        await Assert.That(most.IsSuccess).IsTrue();
        await Assert.That(tooMuch.Error.Code).IsEqualTo(TranslatableText.TooLongCode);
    }
}
