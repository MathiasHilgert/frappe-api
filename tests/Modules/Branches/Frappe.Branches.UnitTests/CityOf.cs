using Frappe.Geo.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.UnitTests;

/// <summary>Whatever is asked, it is a city of Argentina whose clocks follow the rules of a zone.</summary>
internal sealed class CityOf(string timeZone) : IGeoFacade
{
    public ValueTask<Result<GeoLocality>> GetLocalityAsync(string code, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<GeoLocality>>(
            new GeoLocality(
                code,
                "AR",
                "Córdoba",
                new("AR-X", "Córdoba", "province"),
                Within: [],
                Government: null,
                PartOf: null,
                timeZone,
                Centre: null,
                IsRetired: false
            )
        );

    public ValueTask<Result<GeoCountry>> GetCountryAsync(string code, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<GeoCountry>>(
            new GeoCountry(code, "Argentina", "America/Argentina/Buenos_Aires", "ARS", IsRetired: false)
        );

    public ValueTask<Result<IReadOnlyList<GeoCurrency>>> ListCurrenciesOfAsync(
        string countryCode,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask<Result<GeoDivision>> GetDivisionAsync(string code, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<Result<IReadOnlyList<GeoLocalityReference>>> ListLocalityNamesAsync(
        IReadOnlyList<string> codes,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask<Result<IReadOnlyList<GeoLanguage>>> ListLanguagesAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<Result<GeoHolidays>> ListHolidaysAsync(
        string countryCode,
        string? divisionCode,
        string? localityCode,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask<Result<GeoHolidaysOfLocalities>> ListHolidaysOfLocalitiesAsync(
        IReadOnlyList<string> localityCodes,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(Result.Of(new GeoHolidaysOfLocalities([], [], [])));

    public ValueTask<Result<IReadOnlyList<GeoKeptHoliday>>> ListHolidaysOfCalendarsAsync(
        IReadOnlyList<string> places,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();
}
