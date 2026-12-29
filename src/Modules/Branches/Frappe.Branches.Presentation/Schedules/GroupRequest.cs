using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>The branches something is loaded for.</summary>
internal static class GroupRequest
{
    /// <summary>As many as a business has, unless somebody raised it: more goes in several requests.</summary>
    private const int MaxBranches = 50;

    private const string TooManyCode = "branches.group.too_many";
    private const string EmptyCode = "branches.group.empty";

    private static readonly Error TooMany = Error.Validation(
        TooManyCode,
        $"Up to {MaxBranches} branches go in one request."
    );

    private static readonly Error Empty = Error.Validation(EmptyCode, "Say at least one branch.");

    public static IReadOnlyList<BranchId> Read(RequestValidator v, IReadOnlyList<Guid>? branchIds)
    {
        ArgumentNullException.ThrowIfNull(v);
        const string Field = "branchIds";
        if (branchIds is null or { Count: 0 })
            return v.Field(Field, Result.Failure<IReadOnlyList<BranchId>>(Empty));

        return branchIds.Count > MaxBranches
            ? v.Field(Field, Result.Failure<IReadOnlyList<BranchId>>(TooMany))
            : [.. branchIds.Distinct().Select(id => new BranchId(id))];
    }

    public static Loading LoadingOf(bool replaces) => replaces ? Loading.Replaces : Loading.LeavesWhatThereIs;
}
