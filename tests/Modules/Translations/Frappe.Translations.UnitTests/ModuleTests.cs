using Frappe.Translations.Infrastructure;

namespace Frappe.Translations.UnitTests;

public sealed class ModuleTests
{
    [Test]
    public async Task Name_IsTheSchema_AndTheFirstWordOfEveryContract() =>
        await Assert.That(new TranslationsModule().Name).IsEqualTo("translations");
}
