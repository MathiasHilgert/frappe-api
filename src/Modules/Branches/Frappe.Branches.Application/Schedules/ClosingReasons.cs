using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules;

/// <summary>The reasons to close for a while. The ones to close for good are of the end of a branch.</summary>
internal sealed class ClosingReasons(IBranchOptions options)
{
    /// <summary>What is wrong with a reason; nothing when none was said.</summary>
    public async ValueTask<Error?> RefusalOfAsync(ClosingReasonCode? reason, CancellationToken cancellationToken) =>
        reason is not { } code
        || await options.FindReasonAsync(code, cancellationToken) is { IsForGood: false, IsRetired: false }
            ? null
            : BranchErrors.Together(("reason", ClosingReasonCode.Unknown));
}
