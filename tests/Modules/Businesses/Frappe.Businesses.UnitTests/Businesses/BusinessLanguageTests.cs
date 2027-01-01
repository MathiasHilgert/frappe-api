using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Domain;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.UnitTests.Businesses;

public sealed class BusinessLanguageTests
{
    private readonly FakeSurroundings _around = new();
    private readonly FakeCache _cache = new();

    [Test]
    [Arguments("en", "en", "en")]
    [Arguments(null, "es", "es")]
    [Arguments("tlh", "tlh", "es")]
    public async Task NewBusiness_IsAnsweredInItsLanguage_UnlessNobodyKnowsIt(
        string? said,
        string begins,
        string answered
    )
    {
        var language = Language().Begin(said is null ? null : Locale.Create(said).Value);

        await Assert.That(language.Value).IsEqualTo(begins);
        await Assert.That(_around.Locale.Value).IsEqualTo(answered);
    }

    [Test]
    public async Task RepeatedRequest_IsAnsweredInTheLanguageTheBusinessHas()
    {
        Language().GoOn(Locale.Create("fr").Value);

        await Assert.That(_around.Locale.Value).IsEqualTo("fr");
    }

    [Test]
    public async Task ItsCopy_IsTheOnlyOneThatIsDropped()
    {
        await Language().ForgetAsync(CancellationToken.None);

        await Assert.That(_cache.Forgotten.Single().Value).Contains(BusinessLanguage.Name);
    }

    private BusinessLanguage Language()
    {
        TestPrincipal caller = new(
            PrincipalKind.User,
            Guid.CreateVersion7().ToString("D"),
            new(Guid.CreateVersion7()),
            new HashSet<string>(StringComparer.Ordinal)
        );
        return new(_around, _around, _around, _cache, new CacheKeys(caller, _around));
    }
}
