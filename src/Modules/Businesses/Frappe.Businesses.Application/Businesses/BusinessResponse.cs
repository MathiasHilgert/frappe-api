using Frappe.Businesses.Application.Transfers;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>A business as one of its owners sees it.</summary>
/// <param name="Id">What names it in every route.</param>
/// <param name="State">Where it is in its life. Only an open one can be changed.</param>
/// <param name="ClosesOn">When it closes for good, while it is being closed.</param>
/// <param name="Role">What the caller is in it.</param>
/// <param name="Permissions">What the caller may do in it, in every module.</param>
/// <param name="OwnershipTransfer">The owner it is offered to, while they have not answered.</param>
/// <param name="Profile">What it says of itself.</param>
/// <param name="Version">The version of the profile, which is what a change of it sends as <c>If-Match</c>.</param>
internal sealed record BusinessResponse(
    Guid Id,
    BusinessState State,
    DateTimeOffset? ClosesOn,
    OwnerRole Role,
    IReadOnlyList<string> Permissions,
    OwnershipTransferResponse? OwnershipTransfer,
    BusinessProfile Profile,
    long Version
) : IRevised
{
    // Who owns it and whether it is open change apart from the profile. An owner who comes in makes no edit stale.
    string IRevised.Revision =>
        $"{State}:{ClosesOn:O}:{Role}:{OwnershipTransfer?.PersonId}:{OwnershipTransfer?.ExpiresAt:O}:{string.Join(',', Permissions)}";
}
