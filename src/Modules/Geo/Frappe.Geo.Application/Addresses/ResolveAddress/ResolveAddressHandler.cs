using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Addresses.ResolveAddress;

[ExternalEffect]
internal sealed class ResolveAddressHandler(AddressDesk desk, IAddressLocalities localities, ICurrentLocale current)
    : ICommandHandler<ResolveAddress, Result<AddressResolution>>
{
    public async ValueTask<Result<AddressResolution>> Handle(
        ResolveAddress command,
        CancellationToken cancellationToken
    )
    {
        // Only the provider that gave the suggestion can read it: no other one is tried in its place.
        if (!await localities.HasCountryAsync(command.Country, cancellationToken))
            return CountryErrors.NotFound(command.Country);

        var all = desk.Of(command.Country);
        var own = all.Where(provider =>
                string.Equals(provider.Name, command.Suggestion.Provider, StringComparison.Ordinal)
            )
            .ToList();

        // A reference its provider could not have given is unknown before anyone is asked: it costs no call, and it
        // takes nothing from the cap of the day.
        if (all.Count > 0 && (own.Count == 0 || !own[0].Gives(command.Suggestion.Reference)))
        {
            GeoTelemetry.Requested(AddressOperation.Resolve, AddressOutcome.Empty);
            return new AddressResolution(null, AddressGaps.SuggestionUnknown, null);
        }

        AddressSearch search = new(
            command.Country,
            command.Suggestion.Reference,
            Session: null,
            current.Locale.Language
        );
        var (outcome, provider, found) = await desk.AskAsync(
            own,
            AddressOperation.Resolve,
            one => one.ResolveAsync(search, cancellationToken),
            cancellationToken
        );
        GeoTelemetry.Requested(AddressOperation.Resolve, outcome);
        if (found is null)
        {
            var reason = outcome == AddressOutcome.Empty ? AddressGaps.SuggestionUnknown : AddressGaps.Of(outcome);
            return new AddressResolution(null, reason, null);
        }

        var locality = await localities.FindAsync(
            command.Country,
            found.LocalityCode,
            found.LocalityName,
            found.RegionName,
            cancellationToken
        );
        return new AddressResolution(
            new(
                found.Text,
                found.Street,
                found.Number,
                found.PostalCode,
                found.Latitude,
                found.Longitude,
                locality,
                found.LocalityName,
                found.RegionName
            ),
            null,
            provider!.Attribution
        );
    }
}
