using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Addresses;

internal sealed class AddressProviders(IEnumerable<IAddressProvider> known, IOptions<AddressOptions> options)
    : IAddressProviders
{
    public IReadOnlyList<IAddressProvider> For(CountryCode country)
    {
        if (!options.Value.Providers.TryGetValue(country.Value, out var names))
            return [];

        // A name no provider answers to is a provider this release does not have: it is left out, as one not ready.
        return
        [
            .. names
                .Select(name =>
                    known.FirstOrDefault(provider => string.Equals(provider.Name, name, StringComparison.Ordinal))
                )
                .OfType<IAddressProvider>(),
        ];
    }
}
