using Frappe.Geo.Application.Addresses;
using Frappe.Geo.Application.Addresses.ResolveAddress;
using Frappe.Geo.Application.Addresses.SuggestAddresses;
using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Geo.UnitTests.Addresses;

public sealed class AddressHandlerTests
{
    private static readonly SuggestAddresses Typed = new(
        AddressFixtures.Zedland,
        new AddressText("Street 1"),
        new AddressSession("form-1")
    );

    [Test]
    public async Task FirstProviderThatIsReady_Answers_AndTheSuggestionCarriesItsName()
    {
        FakeProvider keyless = new("keyless") { IsReady = false };
        FakeProvider first = new("first") { DailyCap = 10 };
        FakeProvider second = new("second");
        AddressFixtures fixtures = new(keyless, first, second);

        var answer = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);

        await Assert.That(answer.Value.Suggestions.Single().Id).IsEqualTo("first:ref");
        await Assert.That(answer.Value.Suggestions.Single().MainText).IsEqualTo("Street 1");
        await Assert.That(answer.Value.Attribution).IsEqualTo("by first");
        await Assert.That(answer.Value.Reason).IsNull();
        await Assert.That(first.Last).IsEqualTo(new AddressSearch(AddressFixtures.Zedland, "Street 1", "form-1", "es"));
        await Assert.That(keyless.Asked + second.Asked).IsEqualTo(0);
        await Assert.That(fixtures.Counts[(AddressOperation.Suggest, "first")]).IsEqualTo(1);
        await Assert.That(fixtures.Counts.ContainsKey((AddressOperation.Suggest, "keyless"))).IsFalse();
    }

    [Test]
    public async Task ProviderOutOfReach_OrOverItsCap_HandsOverToTheNext()
    {
        FakeProvider capped = new("capped") { DailyCap = 0 };
        FakeProvider down = new("down") { Outcome = ProviderOutcome.Unavailable };
        FakeProvider last = new("last");
        AddressFixtures fixtures = new(capped, down, last);

        var answer = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);

        await Assert.That(answer.Value.Suggestions.Single().Id).IsEqualTo("last:ref");
        await Assert.That(capped.Asked).IsEqualTo(0);
        await Assert.That(down.Asked).IsEqualTo(1);

        // A provider with no cap is not counted: there is nothing to hold it to.
        await Assert.That(fixtures.Counts.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(true, false, nameof(AddressGap.CapReached))]
    [Arguments(false, true, nameof(AddressGap.ProviderUnavailable))]
    [Arguments(true, true, nameof(AddressGap.ProviderUnavailable))]
    [Arguments(false, false, nameof(AddressGap.ProviderUnavailable))]
    public async Task NoProviderLeft_AnswersNothing_AndTheReasonAPersonCanActOn(bool capped, bool down, string reason)
    {
        // A provider that waits for its key is always there: with nothing else, the country is out of reach.
        List<FakeProvider> chain = [new("keyless") { IsReady = false }];
        if (down)
            chain.Add(new("down") { Outcome = ProviderOutcome.Unavailable });

        if (capped)
            chain.Add(new("capped") { DailyCap = 0 });

        if (down)
            chain.Add(new("down-too") { Outcome = ProviderOutcome.Unavailable });

        AddressFixtures fixtures = new([.. chain]);

        var answer = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);

        await Assert.That(answer.Value.Suggestions.Count).IsEqualTo(0);
        await Assert.That(answer.Value.Reason).IsEqualTo(Enum.Parse<AddressGap>(reason));
        await Assert.That(answer.Value.Attribution).IsNull();
    }

    [Test]
    public async Task ProviderThatFindsNothing_EndsTheSearch_WithNoReason()
    {
        FakeProvider first = new("first") { Suggestions = [] };
        FakeProvider second = new("second");
        AddressFixtures fixtures = new(first, second);

        var answer = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);

        await Assert.That(answer.Value.Suggestions.Count).IsEqualTo(0);
        await Assert.That(answer.Value.Reason).IsNull();
        await Assert.That(second.Asked).IsEqualTo(0);
    }

    [Test]
    public async Task CapOfTheDay_IsCountedPerOperation_AndTheCallPastItIsNotMade()
    {
        FakeProvider only = new("only") { DailyCap = 2 };
        AddressFixtures fixtures = new(only);

        var first = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);
        var second = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);
        var third = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);
        var resolved = await Resolving(fixtures)
            .Handle(new(AddressFixtures.Zedland, SuggestionId.Of("only", "ref")), CancellationToken.None);

        await Assert.That(first.Value.Suggestions.Count + second.Value.Suggestions.Count).IsEqualTo(2);
        await Assert.That(third.Value.Reason).IsEqualTo(AddressGap.CapReached);
        await Assert.That(only.Asked).IsEqualTo(3);
        await Assert.That(fixtures.Counts[(AddressOperation.Suggest, "only")]).IsEqualTo(2);
        await Assert.That(resolved.Value.Address).IsNotNull();
        await Assert.That(fixtures.Counts[(AddressOperation.Resolve, "only")]).IsEqualTo(1);
    }

    [Test]
    public async Task CallThatCouldNotBeCounted_FailsWithItsError_NeverAsACapReached_AndNobodyIsAsked()
    {
        var failure = Error.Conflict("geo.address_usage.not_saved", "The count was not saved.");
        FakeProvider capped = new("capped") { DailyCap = 0 };
        FakeProvider uncounted = new("uncounted") { DailyCap = 10 };
        AddressFixtures fixtures = new(uncounted, capped) { CommitFailure = failure };

        var suggested = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);
        var resolved = await Resolving(fixtures)
            .Handle(new(AddressFixtures.Zedland, SuggestionId.Of("uncounted", "ref")), CancellationToken.None);

        await Assert.That(suggested.IsFailure && resolved.IsFailure).IsTrue();
        await Assert.That(suggested.Error).IsEqualTo(failure);
        await Assert.That(resolved.Error).IsEqualTo(failure);
        await Assert.That(uncounted.Asked + capped.Asked).IsEqualTo(0);
        await Assert.That(fixtures.Counts.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Suggestion_IsResolvedByItsOwnProvider_AndFoundInTheCatalogue()
    {
        FakeProvider first = new("first");
        FakeProvider second = new("second");
        AddressFixtures fixtures = new(first, second);

        var answer = await Resolving(fixtures, "en-GB")
            .Handle(new(AddressFixtures.Zedland, SuggestionId.Of("second", "ref:7")), CancellationToken.None);

        var address = answer.Value.Address!;
        await Assert.That(first.Asked).IsEqualTo(0);
        await Assert.That(second.Last).IsEqualTo(new AddressSearch(AddressFixtures.Zedland, "ref:7", null, "en"));
        await Assert.That(fixtures.Looked).IsEqualTo(("0001", "Town", "Region"));
        await Assert.That(address.Locality?.Code).IsEqualTo("ZZ-0001");
        await Assert.That(address.Locality?.Within[0].Name).IsEqualTo("North");
        await Assert
            .That((address.Street, address.Number, address.PostalCode))
            .IsEqualTo(("Street", "1", (string?)null));
        await Assert.That((address.Latitude, address.Longitude)).IsEqualTo((-1.5, 2.5));
        await Assert
            .That((address.Text, address.LocalityName, address.RegionName))
            .IsEqualTo(("Street 1, Town", "Town", "Region"));
        await Assert.That(answer.Value.Attribution).IsEqualTo("by second");
    }

    [Test]
    [Arguments("second", nameof(ProviderOutcome.Unavailable), nameof(AddressGap.ProviderUnavailable))]
    [Arguments("second", nameof(ProviderOutcome.Unknown), nameof(AddressGap.SuggestionUnknown))]
    [Arguments("gone", nameof(ProviderOutcome.Answered), nameof(AddressGap.SuggestionUnknown))]
    public async Task SuggestionThatCannotBeResolved_SaysWhy_AndNoOtherProviderIsAsked(
        string provider,
        string outcome,
        string reason
    )
    {
        FakeProvider first = new("first");
        FakeProvider second = new("second") { Outcome = Enum.Parse<ProviderOutcome>(outcome) };
        AddressFixtures fixtures = new(first, second);

        var answer = await Resolving(fixtures)
            .Handle(new(AddressFixtures.Zedland, SuggestionId.Of(provider, "ref")), CancellationToken.None);

        await Assert.That(answer.Value.Address).IsNull();
        await Assert.That(answer.Value.Reason).IsEqualTo(Enum.Parse<AddressGap>(reason));
        await Assert.That(first.Asked).IsEqualTo(0);
    }

    [Test]
    public async Task CountryThatNamesNoProvider_IsNotSupported_ForEitherRequest()
    {
        AddressFixtures fixtures = new(new FakeProvider("first"));
        var elsewhere = AddressFixtures.NoProviders;

        var suggested = await Suggesting(fixtures).Handle(Typed with { Country = elsewhere }, CancellationToken.None);
        var resolved = await Resolving(fixtures)
            .Handle(new(elsewhere, SuggestionId.Of("first", "ref")), CancellationToken.None);

        await Assert.That(suggested.Value.Reason).IsEqualTo(AddressGap.CountryNotSupported);
        await Assert.That(resolved.Value.Reason).IsEqualTo(AddressGap.CountryNotSupported);
    }

    [Test]
    public async Task CountryTheCatalogueDoesNotHave_IsNotFound_ForEitherRequest_AndNobodyIsAsked()
    {
        FakeProvider first = new("first");
        AddressFixtures fixtures = new(first);
        CountryCode nowhere = new("XX");

        var suggested = await Suggesting(fixtures).Handle(Typed with { Country = nowhere }, CancellationToken.None);
        var resolved = await Resolving(fixtures)
            .Handle(new(nowhere, SuggestionId.Of("first", "ref")), CancellationToken.None);

        await Assert.That(suggested.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(resolved.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(first.Asked).IsEqualTo(0);
    }

    [Test]
    public async Task ReferenceItsProviderNeverGave_IsUnknown_WithNoCall_AndNothingTakenFromTheCap()
    {
        FakeProvider only = new("only") { DailyCap = 1 };
        AddressFixtures fixtures = new(only);

        var forged = await Resolving(fixtures)
            .Handle(new(AddressFixtures.Zedland, SuggestionId.Of("only", "forged/../1")), CancellationToken.None);
        var real = await Resolving(fixtures)
            .Handle(new(AddressFixtures.Zedland, SuggestionId.Of("only", "ref")), CancellationToken.None);

        await Assert.That(forged.Value.Address).IsNull();
        await Assert.That(forged.Value.Reason).IsEqualTo(AddressGap.SuggestionUnknown);
        await Assert.That(only.Asked).IsEqualTo(1);
        await Assert.That(real.Value.Address).IsNotNull();
        await Assert.That(fixtures.Counts[(AddressOperation.Resolve, "only")]).IsEqualTo(1);
    }

    [Test]
    public async Task Language_IsTheOneOfTheRequest_WithoutItsRegion()
    {
        FakeProvider only = new("only");
        AddressFixtures fixtures = new(only);

        var answer = await Suggesting(fixtures, "pt-BR").Handle(Typed, CancellationToken.None);

        await Assert.That(answer.IsSuccess).IsTrue();
        await Assert.That(only.Last!.Language).IsEqualTo("pt");
    }

    [Test]
    public async Task RequestThatRunsAgain_HasTheAnswerAlready_AndNeitherPaysNorCountsAnother()
    {
        FakeProvider down = new("down") { DailyCap = 100, Outcome = ProviderOutcome.Unavailable };
        FakeProvider only = new("only") { DailyCap = 100 };
        AddressFixtures fixtures = new(down, only);
        var run = Suggesting(fixtures);

        var lost = await run.Handle(Typed, CancellationToken.None);
        var answered = await run.Handle(Typed, CancellationToken.None);

        await Assert.That(answered.Value.Suggestions).IsEquivalentTo(lost.Value.Suggestions);
        await Assert.That(answered.Value.Attribution).IsEqualTo("by only");
        await Assert.That((down.Asked, only.Asked)).IsEqualTo((1, 1));
        await Assert.That(fixtures.Counts.Values).IsEquivalentTo([1, 1]);
    }

    [Test]
    public async Task DayOfTheCap_IsTheOneOfUtc_AndACallAfterMidnightIsCountedInTheNext()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero));
        clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("far", TimeSpan.FromHours(-11), "far", "far"));
        AddressFixtures fixtures = new(new FakeProvider("only") { DailyCap = 100 }) { Time = clock };

        var before = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);
        clock.Advance(TimeSpan.FromSeconds(2));
        var after = await Suggesting(fixtures).Handle(Typed, CancellationToken.None);

        await Assert.That(before.IsSuccess && after.IsSuccess).IsTrue();
        await Assert.That(fixtures.Days).IsEquivalentTo([new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 1)]);
    }

    private static SuggestAddressesHandler Suggesting(AddressFixtures fixtures, string locale = "es-AR") =>
        new(fixtures.Desk, fixtures, new Speaking(locale));

    private static ResolveAddressHandler Resolving(AddressFixtures fixtures, string locale = "es-AR") =>
        new(fixtures.Desk, fixtures, new Speaking(locale));

    private sealed class Speaking(string tag) : ICurrentLocale
    {
        public Locale Locale { get; } = Locale.Create(tag).Value;
    }
}
