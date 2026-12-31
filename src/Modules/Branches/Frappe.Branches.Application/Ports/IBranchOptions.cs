using Frappe.Branches.Application.Options;
using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Application.Ports;

internal interface IBranchOptions
{
    /// <summary>The four lists in their order, also what is no longer on offer.</summary>
    Task<StoredOptions> ReadAsync(CancellationToken cancellationToken);

    /// <summary>A type of branch, also one that nobody chooses any more; none when there never was one.</summary>
    Task<BranchType?> FindTypeAsync(BranchTypeCode code, CancellationToken cancellationToken);

    /// <summary>A reason to close, also one that nobody chooses any more; none when there never was one.</summary>
    Task<ClosingReason?> FindReasonAsync(ClosingReasonCode code, CancellationToken cancellationToken);

    /// <summary>Which of these moments of the day are on offer.</summary>
    Task<IReadOnlySet<MomentCode>> OfferedAsync(
        IReadOnlyCollection<MomentCode> moments,
        CancellationToken cancellationToken
    );

    /// <summary>Which of these tags are on offer.</summary>
    Task<IReadOnlySet<TagCode>> OfferedAsync(IReadOnlyCollection<TagCode> tags, CancellationToken cancellationToken);
}
