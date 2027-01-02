using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions.Paging;

namespace Frappe.Geo.UnitTests.Localities;

public sealed class ListLocalitiesHandlerTests
{
    [Test]
    public async Task Filter_IsWrittenAsTheStoredNames_AndEmptyMeansNone()
    {
        var localities = new Localities();
        var handler = new ListLocalitiesHandler(localities);

        var first = await handler.Handle(
            new(new CountryCode("ZZ"), new DivisionCode("ZZ-1"), Search: "  CÓRDOBA ", Page()),
            CancellationToken.None
        );
        var second = await handler.Handle(
            new(new CountryCode("ZZ"), Division: null, Search: " ", Page()),
            CancellationToken.None
        );

        await Assert.That(first.IsSuccess && second.IsSuccess).IsTrue();
        await Assert
            .That(localities.Asked[0])
            .IsEqualTo(new LocalityFilter(new("ZZ"), new DivisionCode("ZZ-1"), "cordoba"));
        await Assert.That(localities.Asked[1]).IsEqualTo(new LocalityFilter(new("ZZ"), null, null));
    }

    [Test]
    public async Task DivisionTheCountryDoesNotHave_IsNotFound_AndSaysItWasTheDivision()
    {
        var localities = new Localities();

        var page = await new ListLocalitiesHandler(localities).Handle(
            new(new CountryCode("ZZ"), new DivisionCode("ZZ-9"), Search: null, Page()),
            CancellationToken.None
        );

        await Assert.That(page.Error.Code).IsEqualTo("geo.division.not_found");
        await Assert.That(page.Error.Message).Contains("'division'");
        await Assert.That(page.Error.Message).DoesNotContain("ZZ-9");
        await Assert.That(localities.Asked).IsEmpty();
    }

    [Test]
    public async Task CountryNobodyListed_IsNotFound_AndNothingIsRead()
    {
        var localities = new Localities();

        var result = await new ListLocalitiesHandler(localities).Handle(
            new(new CountryCode("FR"), null, null, Page()),
            CancellationToken.None
        );

        await Assert.That(result.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(localities.Asked).IsEmpty();
    }

    [Test]
    public async Task Page_CarriesTheTotalOfEveryPage()
    {
        var result = await new ListLocalitiesHandler(new Localities()).Handle(
            new(new CountryCode("ZZ"), null, null, OffsetRequest.Create(2, 1).Value),
            CancellationToken.None
        );

        await Assert.That(result.Value.Total).IsEqualTo(3);
        await Assert.That(result.Value.Items.Select(item => item.Code)).IsEquivalentTo(["ZZ-B"]);
        await Assert.That(result.Value.Page).IsEqualTo(2);
    }

    /// <summary>The total already says that there is nothing there.</summary>
    [Test]
    [Arguments(1, 1)]
    [Arguments(2, 0)]
    public async Task PagePastTheEnd_SaysTheTotal_AndIsNotRead(int page, int reads)
    {
        var localities = new Localities();

        var result = await new ListLocalitiesHandler(localities).Handle(
            new(new CountryCode("ZZ"), null, null, OffsetRequest.Create(page, 3).Value),
            CancellationToken.None
        );

        await Assert.That((result.Value.Total, result.Value.Page)).IsEqualTo((3, page));
        await Assert.That(result.Value.Items).Count().IsEqualTo(reads * 3);
        await Assert.That(localities.Asked).Count().IsEqualTo(reads);
    }

    private static OffsetRequest Page() => OffsetRequest.Create(1, 10).Value;

    private sealed class Localities : IListLocalitiesQueryService
    {
        private static readonly PlaceReference North = new("ZZ-1", "North", new("region", "Region"));
        private static readonly PlaceReference South = new("ZZ-2", "South", new("region", "Region"));

        private static readonly LocalitySummary[] All =
        [
            new("ZZ-A", "Alfa", North, [North], Government: null, PartOf: null),
            new("ZZ-B", "Bravo", North, [North], Government: null, PartOf: null),
            new("ZZ-C", "Charlie", South, [South], Government: null, PartOf: null),
        ];

        public List<LocalityFilter> Asked { get; } = [];

        public Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken) =>
            Task.FromResult(string.Equals(country.Value, "ZZ", StringComparison.Ordinal));

        public Task<bool> HasDivisionAsync(
            CountryCode country,
            DivisionCode division,
            CancellationToken cancellationToken
        ) => Task.FromResult(string.Equals(division.Value, "ZZ-1", StringComparison.Ordinal));

        public Task<IReadOnlyList<LocalitySummary>> ListAsync(
            LocalityFilter filter,
            int skip,
            int take,
            CancellationToken cancellationToken
        )
        {
            Asked.Add(filter);
            return Task.FromResult<IReadOnlyList<LocalitySummary>>([.. All.Skip(skip).Take(take)]);
        }

        public Task<long> CountAsync(LocalityFilter filter, CancellationToken cancellationToken) =>
            Task.FromResult<long>(All.Length);
    }
}
