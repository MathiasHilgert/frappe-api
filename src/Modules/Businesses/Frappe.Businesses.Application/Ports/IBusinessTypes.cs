using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Ports;

/// <summary>The catalogue of what a business can be.</summary>
internal interface IBusinessTypes
{
    /// <summary>Every type on offer, in the order people choose from. There are few by nature.</summary>
    Task<IReadOnlyList<BusinessType>> ListOfferedAsync(CancellationToken cancellationToken);

    /// <summary>The names of these types, in the order given, also of the ones nobody can choose any more.</summary>
    Task<IReadOnlyList<LocalizedText>> NamesOfAsync(
        IReadOnlyList<BusinessTypeCode> codes,
        CancellationToken cancellationToken
    );
}
