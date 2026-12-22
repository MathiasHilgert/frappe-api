using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Addresses;

/// <summary>
/// Asks the address providers of a country, in order, until one answers. A provider that is not ready is skipped; one
/// that reached its cap of the day, or cannot be reached, hands over to the next. Each call is counted before it is
/// made, in a short unit of work of its own: no transaction is open while a provider is asked. A request that runs
/// again, because the database failed it, has the answer already: it neither pays for another nor counts it.
/// </summary>
internal sealed class AddressDesk(
    IAddressProviders providers,
    IAddressUsage usage,
    IUnitOfWorkScope unitOfWork,
    IOncePerRun once,
    TimeProvider time
)
{
    /// <summary>The providers a country names, in its order, ready or not.</summary>
    public IReadOnlyList<IAddressProvider> Of(CountryCode country) => providers.For(country);

    public async Task<(AddressOutcome Outcome, IAddressProvider? Provider, T? Value)> AskAsync<T>(
        IReadOnlyList<IAddressProvider> chain,
        AddressOperation operation,
        Func<IAddressProvider, Task<ProviderAnswer<T>>> ask,
        CancellationToken cancellationToken
    )
        where T : class
    {
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(ask);
        var failed = false;
        var capped = false;
        foreach (var provider in chain.Where(one => one.IsReady))
        {
            var answer = await once.RunAsync(
                $"{operation} {provider.Name}",
                async token => await ReserveAsync(provider, operation, token) ? await ask(provider) : null,
                cancellationToken
            );
            if (answer is null)
            {
                capped = true;
                continue;
            }

            if (answer.Outcome == ProviderOutcome.Answered)
                return (AddressOutcome.Answered, provider, answer.Value);

            if (answer.Outcome == ProviderOutcome.Unknown)
                return (AddressOutcome.Empty, provider, null);

            failed = true;
        }

        // A provider out of reach says more than one over its cap: it is what a person has to look at. A chain whose
        // providers are all waiting for their key is out of reach too; only a country with none is not supported.
        if (failed)
            return (AddressOutcome.Unavailable, null, null);

        if (capped)
            return (AddressOutcome.CapReached, null, null);

        return (chain.Count == 0 ? AddressOutcome.NotSupported : AddressOutcome.Unavailable, null, null);
    }

    private async Task<bool> ReserveAsync(
        IAddressProvider provider,
        AddressOperation operation,
        CancellationToken cancellationToken
    )
    {
        if (provider.DailyCap is not { } cap)
            return true;

        // The day of the cap is the one of UTC, everywhere: one platform, one count.
        var day = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var count = await unitOfWork.RunAsync<Result<int>>(
            async token => await usage.ReserveAsync(day, operation, provider.Name, cap, token) ?? 0,
            writesInbox: false,
            cancellationToken
        );
        if (count.IsFailure || count.Value == 0)
            return false;

        if (count.Value >= cap * GeoTelemetry.NearCap)
            GeoTelemetry.NearItsCap(operation);

        return true;
    }
}
