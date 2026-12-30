using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>
/// Something a branch says it has. What is not said is not told as missing: nobody asked.
/// </summary>
internal sealed class Tag : Option<TagCode>
{
    public const int MaxGroupLength = 20;

    private Tag(TagCode id, LocalizedText name, int position, string group, LocalizedText groupName)
        : base(id, name, position) => (Group, GroupName) = (group, groupName);

    /// <summary>What it is about: the space, the comforts, the accessibility or the mood.</summary>
    public string Group { get; private set; }

    /// <summary>What its group is called. It is the same in every tag of the group.</summary>
    public LocalizedText GroupName { get; private set; }

    public static Tag List(TagCode code, LocalizedText name, int position, string group, LocalizedText groupName) =>
        new(code, name, position, group, groupName);

    /// <summary>Its group is called so, also of one that nobody chooses any more.</summary>
    public void NameGroup(LocalizedText name) => GroupName = name;

    public void Become(LocalizedText name, int position, string group, LocalizedText groupName)
    {
        Offer(name, position);
        (Group, GroupName) = (group, groupName);
    }
}
