using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Countries.GetCountry;

internal sealed class GetCountryHandler(IGetCountryQueryService countries, ICurrentLocale current)
    : IQueryHandler<GetCountry, Result<CountryDetails>>
{
    public async ValueTask<Result<CountryDetails>> Handle(GetCountry query, CancellationToken cancellationToken)
    {
        var country = await countries.GetAsync(query.Code, cancellationToken);
        if (country is null)
            return CountryErrors.NotFound(query.Code);

        var locale = current.Locale;
        return new CountryDetails(
            country.Code,
            country.Name.For(locale),
            country.IsRetired,
            [
                .. country
                    .Currencies.OrderByDescending(one => one.IsDefault)
                    .ThenBy(one => one.Code, StringComparer.Ordinal)
                    .Select(one => new AcceptedCurrency(one.Code, one.Name.For(locale), one.Decimals, one.IsDefault)),
            ],
            [
                .. country
                    .TimeZones.OrderByDescending(one => one.IsDefault)
                    .ThenBy(one => one.Id, StringComparer.Ordinal)
                    .Select(one => new CountryZone(one.Id, one.IsDefault)),
            ],
            [
                .. country
                    .Levels.OrderBy(one => one.Position)
                    .Select(one => new PlaceKind(one.Code, one.Name.For(locale))),
            ]
        );
    }
}
