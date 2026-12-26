using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Addresses.SuggestAddresses;

[ExternalEffect]
internal sealed class SuggestAddressesHandler(AddressDesk desk, IAddressLocalities catalogue, ICurrentLocale current)
    : ICommandHandler<SuggestAddresses, Result<AddressSuggestions>>
{
    public async ValueTask<Result<AddressSuggestions>> Handle(
        SuggestAddresses command,
        CancellationToken cancellationToken
    )
    {
        // A country the catalogue does not have is not found, as under any other route of a country. One it has
        // and that names no provider still answers: the address can be typed by hand.
        if (!await catalogue.HasCountryAsync(command.Country, cancellationToken))
            return CountryErrors.NotFound(command.Country);

        AddressSearch search = new(
            command.Country,
            command.Text.Value,
            command.Session?.Value,
            current.Locale.Language
        );
        var asked = await desk.AskAsync(
            desk.Of(command.Country),
            AddressOperation.Suggest,
            one => one.SuggestAsync(search, cancellationToken),
            cancellationToken
        );
        if (asked.IsFailure)
            return asked.Error;

        var (outcome, provider, found) = asked.Value;
        if (outcome == AddressOutcome.Answered && found is { Count: 0 })
            outcome = AddressOutcome.Empty;

        GeoTelemetry.Requested(AddressOperation.Suggest, outcome);
        if (outcome != AddressOutcome.Answered)
            return new AddressSuggestions([], AddressGaps.Of(outcome), null);

        return new AddressSuggestions(
            [
                .. found!.Select(suggestion => new AddressSuggestion(
                    SuggestionId.Of(provider!.Name, suggestion.Reference).Value,
                    suggestion.Text,
                    suggestion.MainText,
                    suggestion.SecondaryText
                )),
            ],
            null,
            provider!.Attribution
        );
    }
}
