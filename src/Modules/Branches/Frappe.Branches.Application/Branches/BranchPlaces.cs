using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Timetables;
using Frappe.Geo.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches;

/// <summary>What Geo knows of where a branch is.</summary>
internal sealed class BranchPlaces(IGeoFacade geo)
{
    /// <summary>The city of a new branch, with what follows from it. One that no longer exists is not chosen.</summary>
    public async ValueTask<Result<ChosenPlace>> ChooseAsync(LocalityCode code, CancellationToken cancellationToken)
    {
        var locality = await geo.GetLocalityAsync(code.Value, cancellationToken);
        if (locality.IsFailure || locality.Value.IsRetired)
            return LocalityCode.Unknown;

        var country = await geo.GetCountryAsync(locality.Value.Country, cancellationToken);
        if (country.IsFailure || country.Value.IsRetired)
            return LocalityCode.Unknown;

        var zone = LocalZone.Create(locality.Value.TimeZone);
        if (zone.IsFailure)
            return zone.Error;

        return new ChosenPlace(
            new(locality.Value.Code, locality.Value.Name),
            new(country.Value.Code),
            new(country.Value.DefaultCurrency),
            zone.Value
        );
    }

    /// <summary>The names of the cities of some branches, by their code, in one question.</summary>
    public async ValueTask<Result<IReadOnlyDictionary<string, string>>> NameAsync(
        IEnumerable<Branch> branches,
        CancellationToken cancellationToken
    )
    {
        string[] codes = [.. branches.Select(branch => branch.Locality.Value).Distinct(StringComparer.Ordinal)];
        var named = await geo.ListLocalityNamesAsync(codes, cancellationToken);
        return named.IsSuccess
            ? named.Value.ToDictionary(one => one.Code, one => one.Name, StringComparer.Ordinal)
            : named.Error;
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
