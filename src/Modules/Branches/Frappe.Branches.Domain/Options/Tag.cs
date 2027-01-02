using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>
/// Something a branch says it has. What is not said is not told as missing: nobody asked.
/// </summary>
internal sealed class Tag : Option<TagCode>
{
    private Tag(TagCode id, LocalizedText name, int position, TagGroupCode group)
        : base(id, name, position) => Group = group;

    /// <summary>What it is about.</summary>
    public TagGroupCode Group { get; private set; }

    public static Tag List(TagCode code, LocalizedText name, int position, TagGroupCode group) =>
        new(code, name, position, group);

    public void Become(LocalizedText name, int position, TagGroupCode group)
    {
        Offer(name, position);
        Group = group;
    }
}
