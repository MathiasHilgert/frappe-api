using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Domain;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.UnitTests.Profiles;

public sealed class ProfileChoicesTests
{
    private static readonly Locale English = Locale.Create("en").Value;
    private static readonly Locale Klingon = Locale.Create("tlh").Value;

    private readonly ProfileChoices _choices = Choices();

    [Test]
    public async Task NewOne_IsToldHowEachTypeOnOfferIsCalled()
    {
        var names = await _choices.ForNewAsync(
            BusinessBuilder.Types("restaurant", "bar"),
            English,
            CancellationToken.None
        );

        await Assert.That(names.Value["restaurant"]).IsEqualTo("RESTAURANT");
        await Assert.That(names.Value).Count().IsEqualTo(3);
    }

    [Test]
    public async Task EverythingWrong_IsToldAtOnce_TypesFirst()
    {
        var created = await _choices.ForNewAsync(
            BusinessBuilder.Types("spaceship", "bar", "moon"),
            Klingon,
            CancellationToken.None
        );
        var edited = await _choices.RefusalOfAsync(
            new() { MainType = BusinessBuilder.Type("spaceship"), Language = Klingon },
            BusinessBuilder.Profile(BusinessId.New()),
            CancellationToken.None
        );

        await Assert
            .That(string.Join(',', created.Error.FieldErrors.Select(error => error.Field)))
            .IsEqualTo("mainType,otherTypes[1],language");
        await Assert
            .That(string.Join(',', edited!.FieldErrors.Select(error => error.Field)))
            .IsEqualTo("mainType,language");
    }

    /// <summary>A new one has nothing from before, so a type that nobody can choose any more is refused to it.</summary>
    [Test]
    public async Task TypeThatIsNoLongerOffered_IsOnlyForWhoeverHadIt()
    {
        var retired = BusinessBuilder.Type("tea_house");
        var profile = BusinessBuilder.Profile(BusinessId.New());
        BusinessBuilder.Must(profile.Edit(new() { MainType = retired }, BusinessBuilder.Now));

        var kept = await _choices.RefusalOfAsync(new() { MainType = retired }, profile, CancellationToken.None);
        var created = await _choices.ForNewAsync(BusinessBuilder.Types("tea_house"), English, CancellationToken.None);

        await Assert.That(kept).IsNull();
        await Assert.That(created.Error.FieldErrors.Single().Field).IsEqualTo("mainType");
    }

    [Test]
    public async Task ChangesOfNeither_HaveNothingWrong() =>
        await Assert
            .That(
                await _choices.RefusalOfAsync(
                    new() { Name = BusinessName.Create("La Nueva").Value },
                    BusinessBuilder.Profile(BusinessId.New()),
                    CancellationToken.None
                )
            )
            .IsNull();

    private static ProfileChoices Choices()
    {
        FakeSurroundings around = new();
        TestPrincipal caller = new(
            PrincipalKind.User,
            Guid.CreateVersion7().ToString("D"),
            new(Guid.CreateVersion7()),
            new HashSet<string>(StringComparer.Ordinal)
        );
        return new(
            new BusinessTypeCatalogue(new FakeBusinessTypes(), new FakeCache(), new CacheKeys(caller, around), around),
            around
        );
    }
}
