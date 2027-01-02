using Frappe.Platform.Primitives;

namespace Frappe.Geo.Contracts;

/// <summary>
/// What other modules may read of the catalogue of countries and their holidays, synchronously. No business changes
/// it: the catalogue comes from reviewed files, and the holidays from them and from each government's file. A code that was once valid always answers, retired or not, so a module can store it for good.
/// </summary>
public interface IGeoFacade
{
    /// <summary>The most places one call names.</summary>
    const int MaxLocalities = 101;

    /// <summary>The most places whose holidays are asked at once.</summary>
    const int MaxPlacesOfHolidays = 500;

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

    /// <summary>
    /// What follows from being in a city or a town, and no more: for whoever puts something there. It asks the database once.
    /// </summary>
    ValueTask<Result<GeoSite>> GetSiteAsync(string localityCode, CancellationToken cancellationToken);

    /// <summary>
    /// The names of some cities and towns, in no order: for whoever keeps their codes and shows a list. A code that
    /// never was is not in the answer.
    /// </summary>
    /// <param name="codes">At most <see cref="MaxLocalities"/>, which is a page and the one after it.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<IReadOnlyList<GeoLocalityReference>>> ListLocalityNamesAsync(
        IReadOnlyList<string> codes,
        CancellationToken cancellationToken
    );

    /// <summary>Every language content can be written in.</summary>
    ValueTask<Result<IReadOnlyList<GeoLanguage>>> ListLanguagesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The holidays between two days, both included and at most a year apart, of a country, or of a division or a
    /// locality of it, never both: the national ones and those of the places above it, or that govern it, that keep
    /// their own.
    /// </summary>
    ValueTask<Result<GeoHolidays>> ListHolidaysAsync(
        string countryCode,
        string? divisionCode,
        string? localityCode,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// The holidays of some localities between two days, both included and at most a year apart. It asks the same of
    /// the database for one or for many.
    /// </summary>
    /// <param name="localityCodes">At most <see cref="MaxPlacesOfHolidays"/>. One that never was makes it fail.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last one.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<GeoHolidaysOfLocalities>> ListHolidaysOfLocalitiesAsync(
        IReadOnlyList<string> localityCodes,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// The holidays that some calendars list between two days, by date: for whoever knows already which calendars, and
    /// asks what is still kept and its name. A calendar that is not there lists none.
    /// </summary>
    /// <param name="places">The countries and divisions that keep them: at most
    /// <see cref="MaxPlacesOfHolidays"/>.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last one, at most a year later.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<IReadOnlyList<GeoKeptHoliday>>> ListHolidaysOfCalendarsAsync(
        IReadOnlyList<string> places,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    );
}
