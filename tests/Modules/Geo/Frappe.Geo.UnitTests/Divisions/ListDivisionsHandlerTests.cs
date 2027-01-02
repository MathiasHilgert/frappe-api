using Frappe.Geo.Application.Divisions.ListDivisions;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions.Paging;

namespace Frappe.Geo.UnitTests.Divisions;

public sealed class ListDivisionsHandlerTests
{
    [Test]
    public async Task Filter_IsWrittenAsTheStoredNames_AndEmptyMeansNone()
    {
        var divisions = new Divisions();
        var handler = new ListDivisionsHandler(divisions);

        var first = await handler.Handle(
            new(new CountryCode("ZZ"), " Town ", Parent: null, Search: "  CÓRDOBA ", Page()),
            CancellationToken.None
        );
        var second = await handler.Handle(
            new(new CountryCode("ZZ"), " ", Parent: null, Search: string.Empty, Page()),
            CancellationToken.None
        );

        await Assert.That(first.IsSuccess && second.IsSuccess).IsTrue();
        await Assert.That(divisions.Asked[0]).IsEqualTo(new DivisionFilter(new("ZZ"), "town", null, "cordoba"));
        await Assert.That(divisions.Asked[1]).IsEqualTo(new DivisionFilter(new("ZZ"), null, null, null));
    }

    [Test]
    [Arguments("canton", null, "geo.division_kind.not_found", "'kind'")]
    [Arguments("town", "ZZ-9", "geo.division.not_found", "'parent'")]
    [Arguments(null, "ZZ-9", "geo.division.not_found", "'parent'")]
    public async Task FilterThatNamesWhatTheCountryDoesNotHave_IsNotFound_AndSaysWhichOne(
        string? kind,
        string? parent,
        string code,
        string named
    )
    {
        var divisions = new Divisions();

        var page = await new ListDivisionsHandler(divisions).Handle(
            new(new CountryCode("ZZ"), kind, parent is null ? null : new DivisionCode(parent), Search: null, Page()),
            CancellationToken.None
        );

        await Assert.That(page.Error.Code).IsEqualTo(code);
        await Assert.That(page.Error.Message).Contains(named);
        await Assert.That(page.Error.Message).DoesNotContain("ZZ-9");
        await Assert.That(divisions.Asked.Count).IsEqualTo(0);
    }

    [Test]
    public async Task CountryNobodyListed_IsNotFound_AndNothingIsRead()
    {
        var divisions = new Divisions();

        var result = await new ListDivisionsHandler(divisions).Handle(
            new(new CountryCode("FR"), null, null, null, Page()),
            CancellationToken.None
        );

        await Assert.That(result.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(divisions.Asked).IsEmpty();
    }

    [Test]
    public async Task Page_CarriesTheTotalOfEveryPage()
    {
        var result = await new ListDivisionsHandler(new Divisions()).Handle(
            new(new CountryCode("ZZ"), null, null, null, OffsetRequest.Create(2, 1).Value),
            CancellationToken.None
        );

        await Assert.That(result.Value.Total).IsEqualTo(3);
        await Assert.That(result.Value.Items.Select(item => item.Code)).IsEquivalentTo(["ZZ-2"]);
    }

    /// <summary>The total already says that there is nothing there.</summary>
    [Test]
    [Arguments(1, 1)]
    [Arguments(2, 0)]
    public async Task PagePastTheEnd_SaysTheTotal_AndIsNotRead(int page, int reads)
    {
        var divisions = new Divisions();

        var result = await new ListDivisionsHandler(divisions).Handle(
            new(new CountryCode("ZZ"), null, null, null, OffsetRequest.Create(page, 3).Value),
            CancellationToken.None
        );

        await Assert.That((result.Value.Total, result.Value.Page)).IsEqualTo((3, page));
        await Assert.That(result.Value.Items).Count().IsEqualTo(reads * 3);
        await Assert.That(divisions.Asked).Count().IsEqualTo(reads);
    }

    private static OffsetRequest Page() => OffsetRequest.Create(1, 10).Value;

    private sealed class Divisions : IListDivisionsQueryService
    {
        private static readonly DivisionSummary[] All =
        [
            new("ZZ-1", "Alfa", new("region", "Region"), Parent: null, Within: []),
            new("ZZ-2", "Bravo", new("region", "Region"), Parent: null, Within: []),
            new("ZZ-3", "Charlie", new("region", "Region"), Parent: null, Within: []),
        ];

        public List<DivisionFilter> Asked { get; } = [];

        public Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken) =>
            Task.FromResult(string.Equals(country.Value, "ZZ", StringComparison.Ordinal));

        public Task<bool> HasKindAsync(CountryCode country, string kind, CancellationToken cancellationToken) =>
            Task.FromResult(string.Equals(kind, "town", StringComparison.Ordinal));

        public Task<bool> HasDivisionAsync(
            CountryCode country,
            DivisionCode division,
            CancellationToken cancellationToken
        ) => Task.FromResult(string.Equals(division.Value, "ZZ-1", StringComparison.Ordinal));

        public Task<IReadOnlyList<DivisionSummary>> ListAsync(
            DivisionFilter filter,
            int skip,
            int take,
            CancellationToken cancellationToken
        )
        {
            Asked.Add(filter);
            return Task.FromResult<IReadOnlyList<DivisionSummary>>([.. All.Skip(skip).Take(take)]);
        }

        public Task<long> CountAsync(DivisionFilter filter, CancellationToken cancellationToken) =>
            Task.FromResult<long>(All.Length);
    }
}
