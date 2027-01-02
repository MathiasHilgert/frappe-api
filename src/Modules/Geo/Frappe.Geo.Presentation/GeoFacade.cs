using Frappe.Geo.Application.Countries.GetCountry;
using Frappe.Geo.Application.Divisions.GetDivision;
using Frappe.Geo.Application.Holidays;
using Frappe.Geo.Application.Holidays.ListHolidays;
using Frappe.Geo.Application.Holidays.ListHolidaysOfCalendars;
using Frappe.Geo.Application.Holidays.ListHolidaysOfLocalities;
using Frappe.Geo.Application.Languages.ListLanguages;
using Frappe.Geo.Application.Localities.GetLocality;
using Frappe.Geo.Application.Localities.GetSite;
using Frappe.Geo.Application.Localities.ListLocalityNames;
using Frappe.Geo.Application.Places;
using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Presentation;

/// <summary>The answers of the module's own queries, as plain values: what was not found reaches the caller as it is.</summary>
internal sealed class GeoFacade(
    IQueryHandler<GetCountry, Result<CountryDetails>> countries,
    IQueryHandler<GetDivision, Result<DivisionDetails>> divisions,
    IQueryHandler<GetLocality, Result<LocalityDetails>> localities,
    IQueryHandler<GetSite, Result<Site>> sites,
    IQueryHandler<ListLocalityNames, Result<LocalityNames>> names,
    IQueryHandler<ListLanguages, Result<OffsetPage<LanguageSummary>>> languages,
    IQueryHandler<ListHolidays, Result<HolidayList>> holidays,
    IQueryHandler<ListHolidaysOfLocalities, Result<GeoHolidaysOfLocalities>> ofLocalities,
    IQueryHandler<ListHolidaysOfCalendars, Result<HolidaysOfCalendars>> ofCalendars
) : IGeoFacade
{
    public async ValueTask<Result<GeoCountry>> GetCountryAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        var found = await countries.Handle(new(CountryCode.From(code)), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        var country = found.Value;
        return new GeoCountry(
            country.Code,
            country.Name,
            country.TimeZones[0].Id,
            country.Currencies[0].Code,
            country.IsRetired
        );
    }

    public async ValueTask<Result<IReadOnlyList<GeoCurrency>>> ListCurrenciesOfAsync(
        string countryCode,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(countryCode);
        var found = await countries.Handle(new(CountryCode.From(countryCode)), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        GeoCurrency[] accepted =
        [
            .. found.Value.Currencies.Select(one => new GeoCurrency(one.Code, one.Decimals, one.IsDefault)),
        ];
        return accepted;
    }

    public async ValueTask<Result<GeoDivision>> GetDivisionAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        var found = await divisions.Handle(new(Country: null, DivisionCode.From(code)), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        var division = found.Value;
        return new GeoDivision(
            division.Code,
            division.Country,
            division.Kind.Code,
            division.Name,
            division.Parent is { } parent ? Seen(parent) : null,
            [.. division.Within.Select(Seen)],
            division.TimeZone,
            division.IsRetired
        );
    }

    public async ValueTask<Result<GeoLocality>> GetLocalityAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        var found = await localities.Handle(new(Country: null, LocalityCode.From(code)), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        var locality = found.Value;
        return new GeoLocality(
            locality.Code,
            locality.Country,
            locality.Name,
            Seen(locality.Division),
            [.. locality.Within.Select(Seen)],
            locality.Government is { } government ? Seen(government) : null,
            locality.PartOf is { } whole ? new(whole.Code, whole.Name) : null,
            locality.TimeZone,
            locality.Centre is { } centre ? new(centre.Latitude, centre.Longitude) : null,
            locality.IsRetired
        );
    }

    public async ValueTask<Result<GeoSite>> GetSiteAsync(string localityCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(localityCode);
        var found = await sites.Handle(new(LocalityCode.From(localityCode)), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        var site = found.Value;
        return new GeoSite(
            site.Code,
            site.Name,
            site.Country,
            site.Currency,
            site.TimeZone,
            site.Centre is { } centre ? new(centre.Latitude, centre.Longitude) : null,
            site.IsRetired
        );
    }

    public async ValueTask<Result<IReadOnlyList<GeoLocalityReference>>> ListLocalityNamesAsync(
        IReadOnlyList<string> codes,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(codes);
        var found = await names.Handle(new([.. codes.Select(LocalityCode.From)]), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        GeoLocalityReference[] named =
        [
            .. found.Value.Localities.Select(one => new GeoLocalityReference(one.Code, one.Name)),
        ];
        return named;
    }

    public async ValueTask<Result<IReadOnlyList<GeoLanguage>>> ListLanguagesAsync(CancellationToken cancellationToken)
    {
        List<GeoLanguage> all = [];
        for (var number = 1; ; number++)
        {
            var page = await languages.Handle(
                new(OffsetRequest.Create(number, PageLimits.Max).Value),
                cancellationToken
            );
            if (page.IsFailure)
                return page.Error;

            all.AddRange(
                page.Value.Items.Select(one => new GeoLanguage(
                    one.Tag,
                    one.OwnName,
                    one.Direction == WritingDirection.Rtl ? "rtl" : "ltr"
                ))
            );
            if (all.Count >= page.Value.Total || page.Value.Items.Count == 0)
                return all;
        }
    }

    public async ValueTask<Result<GeoHolidays>> ListHolidaysAsync(
        string countryCode,
        string? divisionCode,
        string? localityCode,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(countryCode);
        var query = ListHolidays.Create(
            CountryCode.From(countryCode),
            divisionCode is null ? null : DivisionCode.From(divisionCode),
            localityCode is null ? null : LocalityCode.From(localityCode),
            first,
            last
        );
        if (query.IsFailure)
            return query.Error;

        var found = await holidays.Handle(query.Value, cancellationToken);
        if (found.IsFailure)
            return found.Error;

        var list = found.Value;
        return new GeoHolidays(
            [
                .. list.Holidays.Select(one => new GeoHoliday(
                    one.Key,
                    new GeoPlaceReference(one.Place.Code, one.Place.Name, one.Place.Kind.Code),
                    one.Date,
                    one.Name,
                    one.Category.Code,
                    one.IsDayOff,
                    one.IsCommercial,
                    one.Community?.Code,
                    one.IsProvisional
                )),
            ],
            [.. list.Missing.Select(gap => $"{gap.Place.Code}/{gap.Year}")]
        );
    }

    public async ValueTask<Result<GeoHolidaysOfLocalities>> ListHolidaysOfLocalitiesAsync(
        IReadOnlyList<string> localityCodes,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(localityCodes);
        var span = HolidaySpan.Create(first, last);
        if (span.IsFailure)
            return span.Error;

        LocalityCode[] codes = [.. localityCodes.Select(LocalityCode.From)];
        return await ofLocalities.Handle(new(codes, span.Value), cancellationToken);
    }

    public async ValueTask<Result<IReadOnlyList<GeoKeptHoliday>>> ListHolidaysOfCalendarsAsync(
        IReadOnlyList<string> places,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(places);
        var span = HolidaySpan.Create(first, last);
        if (span.IsFailure)
            return span.Error;

        var found = await ofCalendars.Handle(new(places, span.Value), cancellationToken);
        return found.IsSuccess ? Result.Of(found.Value.Holidays) : found.Error;
    }

    private static GeoDivisionReference Seen(PlaceReference division) =>
        new(division.Code, division.Name, division.Kind.Code);
}
