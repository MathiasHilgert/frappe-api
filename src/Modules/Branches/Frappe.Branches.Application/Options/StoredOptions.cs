using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Application.Options;

/// <summary>What is on offer of the four lists, as it is stored, with their texts in every language.</summary>
internal sealed record StoredOptions(
    IReadOnlyList<BranchType> Types,
    IReadOnlyList<Tag> Tags,
    IReadOnlyList<DayMoment> Moments,
    IReadOnlyList<ClosingReason> Reasons
);
