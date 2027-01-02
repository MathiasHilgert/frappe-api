using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Application.Options;

/// <summary>
/// The lists as they are stored, also what is no longer on offer, with their texts in every language.
/// </summary>
internal sealed record StoredOptions(
    IReadOnlyList<BranchType> Types,
    IReadOnlyList<TagGroup> TagGroups,
    IReadOnlyList<Tag> Tags,
    IReadOnlyList<DayMoment> Moments,
    IReadOnlyList<ClosingReason> Reasons
);
