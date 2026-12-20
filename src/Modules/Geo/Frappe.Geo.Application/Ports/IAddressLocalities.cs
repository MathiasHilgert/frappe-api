using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Domain.Countries;

namespace Frappe.Geo.Application.Ports;

/// <summary>The catalogue, as an address needs it: its country, and the locality an address of a provider is in.</summary>
internal interface IAddressLocalities
{
    /// <summary>Whether the catalogue has that country: an address is asked for under one it has.</summary>
    Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken);

    /// <summary>
    /// The locality with that official code, as a list of localities shows it; or, with no such code, the one locality of that name inside the
    /// division of that name, at any level above it. A piece of a locality gives way to its whole when both have the
    /// name. None when nothing matches, or more than one does: a guess is worse.
    /// </summary>
    Task<LocalitySummary?> FindAsync(
        CountryCode country,
        string? code,
        string? name,
        string? region,
        CancellationToken cancellationToken
    );
}
