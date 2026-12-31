namespace Frappe.Branches.Infrastructure.Persistence.Options;

/// <summary>What <c>branch-options.json</c> says, with its texts by language.</summary>
internal sealed record ListedOptions(
    IReadOnlyList<ListedOptions.ListedType> Types,
    IReadOnlyList<ListedOptions.ListedTagGroup> TagGroups,
    IReadOnlyList<ListedOptions.ListedTag> Tags,
    IReadOnlyList<ListedOptions.ListedMoment> Moments,
    IReadOnlyList<ListedOptions.ListedReason> Reasons
)
{
    internal sealed record ListedType(
        string Code,
        IReadOnlyDictionary<string, string> Name,
        IReadOnlyDictionary<string, string> Description,
        IReadOnlyList<string> Proposes,
        bool ShowsAddress,
        bool HasStops
    );

    internal sealed record ListedTagGroup(string Code, IReadOnlyDictionary<string, string> Name);

    internal sealed record ListedTag(string Code, string Group, IReadOnlyDictionary<string, string> Name);

    internal sealed record ListedMoment(string Code, IReadOnlyDictionary<string, string> Name);

    internal sealed record ListedReason(string Code, bool IsForGood, IReadOnlyDictionary<string, string> Name);
}
