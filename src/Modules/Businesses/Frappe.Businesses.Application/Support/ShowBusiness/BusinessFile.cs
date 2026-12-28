using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Businesses.Application.Support.ShowBusiness;

/// <summary>A business as support sees it. It names nobody: who is behind an id is asked to them.</summary>
internal sealed record BusinessFile(
    Guid Id,
    string? Name,
    BusinessState State,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? ClosesOn,
    DateTimeOffset? SuspendedAt,
    SuspensionReason? SuspensionReason,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? ErasedAt,
    IReadOnlyList<OwnerFile> Owners,
    int OpenInvitations,
    Guid? OfferedTo,
    IReadOnlyList<TransferFile> Transfers
)
{
    /// <summary>Where its logo is seen, small. Nobody sees it, support neither, while the business is not open.</summary>
    public Uri? LogoUrl { get; init; }

    /// <summary>How the deletion of what was kept goes; none for a business that was not erased.</summary>
    public TenantErasure? Erasure { get; init; }
}
