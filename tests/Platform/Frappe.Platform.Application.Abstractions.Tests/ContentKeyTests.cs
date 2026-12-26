using Frappe.Platform.Application.Abstractions.Caching;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class ContentKeyTests
{
    [Test]
    public async Task Key_IsTheSameForTheSameContent_AndDoesNotSayIt()
    {
        var key = ContentKey.Of("samples.text", "Entrada", "en");

        await Assert.That(ContentKey.Of("samples.text", "Entrada", "en")).IsEqualTo(key);
        await Assert.That(key.Value).StartsWith("content:samples.text:");
        await Assert.That(key.Value).DoesNotContain("Entrada");
        await Assert.That(key.ToString()).IsEqualTo(key.Value);
    }

    [Test]
    public async Task Key_ChangesWithAnyPart_AndNoPartPassesForAnother()
    {
        ContentKey[] keys =
        [
            ContentKey.Of("samples.text", "Entrada", "en"),
            ContentKey.Of("samples.text", "en", "Entrada"),
            ContentKey.Of("samples.text", "Entrada", "en", string.Empty),
            ContentKey.Of("samples.text", "Entradaen"),
            ContentKey.Of("samples.text", "Entrada", "de"),
            ContentKey.Of("samples.other", "Entrada", "en"),
        ];

        await Assert.That(keys.Distinct().Count()).IsEqualTo(keys.Length);
    }

    [Test]
    public async Task NameWithoutItsModule_IsRefused()
    {
        var build = () => ContentKey.Of("text", "Entrada");

        await Assert.That(build).Throws<ArgumentException>();
    }
}
