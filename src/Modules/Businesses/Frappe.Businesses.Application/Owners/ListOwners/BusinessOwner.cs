using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Owners.ListOwners;

/// <summary>An owner, as the others see them.</summary>
/// <param name="PersonId">What names them.</param>
/// <param name="GivenName">What they are called. None while it cannot be read.</param>
/// <param name="FamilyName">Their family name, when they gave one.</param>
/// <param name="Email">Where they are written to. None while it cannot be read.</param>
/// <param name="Role">What they are among the owners.</param>
/// <param name="Since">When they came in.</param>
internal sealed record BusinessOwner(
    Guid PersonId,
    string? GivenName,
    string? FamilyName,
    string? Email,
    OwnerRole Role,
    DateTimeOffset Since
)
{
    /// <summary>Which one, and nothing of the person: this is what a log would keep.</summary>
    public override string ToString() => $"{nameof(BusinessOwner)} {PersonId:D}";
}
