using Frappe.Businesses.Domain.Types;

namespace Frappe.Businesses.Application.Ports;

/// <summary>The catalogue of what a business can be.</summary>
internal interface IBusinessTypes
{
    /// <summary>Every type on offer, in the order people choose from. There are few by nature.</summary>
    Task<IReadOnlyList<BusinessType>> ListOfferedAsync(CancellationToken cancellationToken);
}
