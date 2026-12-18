using Frappe.Geo.Application.Addresses;

namespace Frappe.Geo.Application.Ports;

/// <summary>How many calls each provider got in a day, counted in one place for every replica.</summary>
internal interface IAddressUsage
{
    /// <summary>
    /// Counts one more call, unless the day already reached its cap. The count and the check are one step, so two
    /// replicas cannot both take the last call.
    /// </summary>
    /// <returns>The count of the day with this call, or none when the cap was already reached.</returns>
    Task<int?> ReserveAsync(
        DateOnly day,
        AddressOperation operation,
        string provider,
        int cap,
        CancellationToken cancellationToken
    );
}
