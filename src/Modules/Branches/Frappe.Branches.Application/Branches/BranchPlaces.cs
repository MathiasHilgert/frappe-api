using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Timetables;
using Frappe.Geo.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches;

/// <summary>What Geo knows of where a branch is.</summary>
internal sealed class BranchPlaces(IGeoFacade geo)
{
    /// <summary>
    /// In kilometres. A point that is further is usually a mistake, and somebody confirms it when it is not.
    /// </summary>
    private const double FarFromTheCity = 30;

    /// <summary>The city of a new branch, with what follows from it. One that no longer exists is not chosen.</summary>
    public async ValueTask<Result<ChosenPlace>> ChooseAsync(LocalityCode code, CancellationToken cancellationToken)
    {
        var found = await geo.GetSiteAsync(code.Value, cancellationToken);
        if (found.IsFailure || found.Value.IsRetired)
            return LocalityCode.Unknown;

        var site = found.Value;
        var zone = LocalZone.Create(site.TimeZone);
        if (zone.IsFailure)
            return zone.Error;

        return new ChosenPlace(
            new(site.Code, site.Name),
            new(site.Country),
            new(site.Currency),
            zone.Value,
            site.Centre is { } centre ? MapPoint.Create(centre.Latitude, centre.Longitude).Value : null
        );
    }

    /// <summary>
    /// The place a branch goes to: a city of its country, with the point near it. A few cities have no centre in their
    /// source, and there nobody can tell.
    /// </summary>
    public async ValueTask<Result<ChosenPlace>> PutAsync(
        Branch branch,
        MapPoint? point,
        LocalityCode locality,
        bool confirmsDistance,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(branch);
        var place = await ChooseAsync(locality, cancellationToken);
        if (place.IsFailure)
            return BranchErrors.Together(("locality", place.Error))!;

        if (place.Value.Country != branch.Country)
            return BranchErrors.OtherCountry;

        var distance = place.Value.Centre is { } centre ? point?.KilometresTo(centre) : null;
        return distance > FarFromTheCity && !confirmsDistance ? BranchErrors.PointIsFar(distance.Value) : place;
    }

    /// <summary>
    /// The names of some cities, by their code: in one question, unless they are more than Geo names at once.
    /// </summary>
    public async ValueTask<Result<IReadOnlyDictionary<string, string>>> NameAsync(
        IEnumerable<LocalityCode> localities,
        CancellationToken cancellationToken
    )
    {
        string[] codes = [.. localities.Select(locality => locality.Value).Distinct(StringComparer.Ordinal)];
        Dictionary<string, string> names = new(StringComparer.Ordinal);
        foreach (var some in codes.Chunk(IGeoFacade.MaxLocalities))
        {
            var named = await geo.ListLocalityNamesAsync(some, cancellationToken);
            if (named.IsFailure)
                return named.Error;

            foreach (var one in named.Value)
                names[one.Code] = one.Name;
        }

        return names;
    }

    /// <summary>Whether a branch of that country may work in that money.</summary>
    public async ValueTask<Result<bool>> AcceptsAsync(
        CountryCode country,
        CurrencyCode currency,
        CancellationToken cancellationToken
    )
    {
        var accepted = await geo.ListCurrenciesOfAsync(country.Value, cancellationToken);
        return accepted.IsSuccess
            ? accepted.Value.Any(one => string.Equals(one.Code, currency.Value, StringComparison.Ordinal))
            : accepted.Error;
    }
}
