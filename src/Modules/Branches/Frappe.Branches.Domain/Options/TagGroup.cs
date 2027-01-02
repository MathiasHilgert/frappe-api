using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>What some tags are about: the space, the comforts, the accessibility or the mood.</summary>
internal sealed class TagGroup : Option<TagGroupCode>
{
    private TagGroup(TagGroupCode id, LocalizedText name, int position)
        : base(id, name, position) { }

    public static TagGroup List(TagGroupCode code, LocalizedText name, int position) => new(code, name, position);

    public void Become(LocalizedText name, int position) => Offer(name, position);
}
