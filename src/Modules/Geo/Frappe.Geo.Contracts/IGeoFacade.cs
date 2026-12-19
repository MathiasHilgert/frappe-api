using Frappe.Platform.Primitives;

namespace Frappe.Geo.Contracts;

/// <summary>
/// What other modules may read of the catalogue of countries, synchronously. Nobody changes it: it comes from
/// reviewed files. A code that was once valid always answers, retired or not, so a module can store it for good.
/// </summary>
public interface IGeoFacade
{
    ValueTask<Result<GeoCountry>> GetCountryAsync(string code, CancellationToken cancellationToken);

    /// <summary>The currencies the platform accepts in a country, the default first.</summary>
    ValueTask<Result<IReadOnlyList<GeoCurrency>>> ListCurrenciesOfAsync(
        string countryCode,
        CancellationToken cancellationToken
    );

    /// <summary>A division by its code, with the time zone it is in.</summary>
    ValueTask<Result<GeoDivision>> GetDivisionAsync(string code, CancellationToken cancellationToken);

    /// <summary>A city or a town by its code, with the division and the time zone it is in.</summary>
    ValueTask<Result<GeoLocality>> GetLocalityAsync(string code, CancellationToken cancellationToken);

    /// <summary>Every language content can be written in.</summary>
    ValueTask<Result<IReadOnlyList<GeoLanguage>>> ListLanguagesAsync(CancellationToken cancellationToken);
}
