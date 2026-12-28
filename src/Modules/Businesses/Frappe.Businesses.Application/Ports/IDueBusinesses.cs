using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>The businesses with something due: an invitation or an offer that is over, or an invitation that has been over
/// for a day.</summary>
internal interface IDueBusinesses
{
    /// <summary>Some of them, when there are many.</summary>
    Task<IReadOnlyList<BusinessId>> ListAsync(DateTimeOffset asOf, CancellationToken cancellationToken);
}
