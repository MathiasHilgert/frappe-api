using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>A platform that speaks English, Spanish and the Spanish of Argentina, where Guaraní is also written.</summary>
public sealed class KnownLanguagesTests
{
    [Test]
    [Arguments("en", true)]
    [Arguments("ES-ar", true)]
    [Arguments("gn", true)]
    [Arguments("gn-PY", true)]
    [Arguments("es-CO", true)]
    [Arguments("en-AR", true)]
    [Arguments("es-419", true)]
    [Arguments("ja", false)]
    [Arguments("ja-JP", false)]
    [Arguments("xx", false)]
    [Arguments("xx-nope", false)]
    [Arguments("es-nope", false)]
    [Arguments("es-ZZ", false)]
    [Arguments("es-abc", false)]
    [Arguments("es-1994", false)]
    [Arguments("es-x-AR", false)]
    [Arguments("es-AR-MX", false)]
    public async Task Language_IsKnown_WhenThePlatformHasIt_OrItIsTheOneOfAnotherCountry(string tag, bool isKnown)
    {
        await using var services = new ServiceCollection()
            .AddFrappeTriggers()
            .Configure<LocalizationOptions>(options =>
            {
                options.Supported.Add("es");
                options.Supported.Add("es-AR");
                options.Content.Add("gn");
            })
            .BuildServiceProvider();

        var languages = services.GetRequiredService<IKnownLanguages>();

        await Assert.That(languages.Has(Locale.Create(tag).Value)).IsEqualTo(isKnown);
    }
}
