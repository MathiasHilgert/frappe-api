using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Businesses.CreateBusiness;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Businesses.UnitTests.Businesses;

public sealed class CreateBusinessHandlerTests
{
    private readonly PersonId _person = new(Guid.CreateVersion7());
    private readonly BusinessId _id = BusinessId.New();
    private readonly FakeCreationRepository _creations = new();
    private readonly FakeBusinesses _businesses = new();
    private readonly FakeSurroundings _around = new();
    private readonly FakeCache _cache = new();
    private readonly FakeTranslations _translations = new();

    [Test]
    public async Task Business_IsCreatedWithItsProfile_AndItsRequestIsKept()
    {
        var created = await CreateAsync();

        var business = _businesses.Added.Single();
        var kept = _creations.Kept.Single();
        await Assert.That(business.Id).IsEqualTo(_id);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_person);
        await Assert.That(_businesses.Profiles.Single().Id).IsEqualTo(_id);
        await Assert
            .That((kept.PersonId, kept.Key, kept.RequestHash, kept.BusinessId, kept.CreatedAt))
            .IsEqualTo((_person, "key-1", "hash-1", _id, BusinessBuilder.Now));
        await Assert.That(created.Value.Id).IsEqualTo(_id.Value);
        await Assert.That(created.Value.Role).IsEqualTo(OwnerRole.PrimaryOwner);
        await Assert.That(created.Value.Profile.Language).IsEqualTo("es");
        await Assert.That(created.Value.Profile.MainType).IsEqualTo(new NamedType("restaurant", "RESTAURANT"));
        await Assert
            .That(string.Join(',', created.Value.Permissions))
            .IsEqualTo(
                "businesses.business.close,businesses.business.view,businesses.owner.invite,businesses.owner_invitation.view,businesses.ownership_transfer.offer,menus.menu.edit,menus.menu.view"
            );
        await Assert.That(_cache.Forgotten).Count().IsEqualTo(1);
    }

    [Test]
    public async Task RequestThatWasMade_IsAnsweredWithItsBusiness_AsItIsNow()
    {
        _creations.Before = new(Made(_id), PrimaryOf: 10);
        _businesses.Stored = Stored(_id, name: "Changed since");

        var again = await CreateAsync();

        await Assert.That(again.Value.Profile.Name).IsEqualTo("Changed since");
        // The first one may have ended without dropping it: whoever repeats a request does not know how it went.
        await Assert.That(_cache.Forgotten).Count().IsEqualTo(1);
        await Assert.That(_businesses.Added).IsEmpty();
        await Assert.That(_creations.Kept).IsEmpty();
    }

    [Test]
    public async Task KeyOfAnotherRequest_IsRefused()
    {
        _creations.Before = new(Made(_id, hash: "hash-of-another"), PrimaryOf: 1);

        var refused = await CreateAsync();

        await Assert.That(refused.Error).IsEqualTo(RequestKeyErrors.Reused);
    }

    /// <summary>Two first clicks were each given a business to work in, and the other one ended first.</summary>
    [Test]
    public async Task ClickThatLost_CreatesNothing_AndIsToldToAskAgain()
    {
        _creations.Before = new(Made(BusinessId.New()), PrimaryOf: 1);

        var lost = await CreateAsync();

        await Assert.That(lost.Error).IsEqualTo(RequestKeyErrors.InProgress);
        await Assert.That(_businesses.Added).IsEmpty();
    }

    [Test]
    public async Task BusinessNobodyEntersAnyMore_IsNotAnswered()
    {
        _creations.Before = new(Made(_id), PrimaryOf: 0);

        var gone = await CreateAsync();

        await Assert.That(gone.Error).IsEqualTo(BusinessErrors.NotFound);
    }

    [Test]
    [Arguments(9, 10, true)]
    [Arguments(10, 10, false)]
    [Arguments(10, 11, true)]
    public async Task Person_HasUpToTheirLimit(int has, int limit, bool isCreated)
    {
        _creations.Limit = limit;
        _creations.Before = new(Made: null, has);

        var created = await CreateAsync();

        await Assert.That(created.IsSuccess).IsEqualTo(isCreated);
        if (!isCreated)
            await Assert.That(created.Error.Code).IsEqualTo(BusinessErrors.LimitReachedCode);
    }

    [Test]
    public async Task WhatItWrites_IsAskedInEveryOtherLanguage_AndNothingWhenItWritesNothing()
    {
        BusinessBuilder.Must(await CreateAsync(phrase: Phrase.Create("Sobremesas largas").Value));
        var asked = _translations.Asked.Single();
        BusinessBuilder.Must(await CreateAsync());

        await Assert.That(asked.Subject).IsEqualTo($"businesses.profile.phrase:{_id.Value:D}");
        await Assert.That(asked.SourceLanguage).IsEqualTo("es");
        await Assert.That(string.Join(',', asked.TargetLanguages!)).IsEqualTo("en,fr");
        await Assert.That(asked.Texts.Single().Text).IsEqualTo("Sobremesas largas");
        await Assert.That(asked.Texts.Single().Kind).IsEqualTo("PHRASE");
        await Assert.That(asked.Texts.Single().Surrounding.Single()).IsEqualTo("TYPE: RESTAURANT, BAR");
        await Assert.That(_translations.Asked).Count().IsEqualTo(1);
    }

    [Test]
    public async Task TypeOrLanguageNobodyKnows_IsRefused_AndNothingIsCreated()
    {
        var type = await CreateAsync(types: BusinessBuilder.Types("spaceship"));
        var language = await CreateAsync(language: Locale.Create("tlh").Value);

        await Assert.That(type.Error.FieldErrors.Single().Code).IsEqualTo(BusinessTypeCode.UnknownCode);
        await Assert.That(language.Error.FieldErrors.Single().Code).IsEqualTo(ProfileErrors.UnknownLanguageCode);
        await Assert.That(_businesses.Added).IsEmpty();
    }

    private static StoredBusiness Stored(BusinessId id, string name) =>
        new(
            new(ClosedAt: null, ClosesOn: null, SuspendedAt: null, ArchivedAt: null, ErasedAt: null),
            OwnerRole.PrimaryOwner,
            TransferOffer: null,
            IsOfferedToThem: false,
            BusinessBuilder.Profile(id, name),
            FakeBusinessTypes.Names
        );

    private CreationRequest Made(BusinessId id, string hash = "hash-1") =>
        new(_person, "key-1", hash, id, BusinessBuilder.Now);

    private async Task<Result<BusinessResponse>> CreateAsync(
        TypesChosen? types = null,
        Locale? language = null,
        Phrase? phrase = null
    )
    {
        TestPrincipal caller = new(
            PrincipalKind.User,
            _person.Value.ToString("D"),
            new(_id.Value),
            new HashSet<string>(StringComparer.Ordinal)
        );
        CacheKeys keys = new(caller, _around);
        CreateBusinessHandler handler = new(
            _creations,
            _businesses,
            _businesses,
            _businesses,
            new ProfileChoices(new BusinessTypeCatalogue(new FakeBusinessTypes(), _cache, keys, _around), _around),
            new BusinessLanguage(_around, _around, _around, _cache, keys),
            new BusinessPresenter(_around, _around),
            _translations.Translator,
            caller,
            _around,
            new FakeTimeProvider(BusinessBuilder.Now)
        );
        return await handler.Handle(
            new(
                BusinessName.Create("La Esquina").Value,
                types ?? BusinessBuilder.Types("restaurant", "bar"),
                language,
                phrase,
                Description: null,
                new ContactDetails()
            ),
            CancellationToken.None
        );
    }
}
