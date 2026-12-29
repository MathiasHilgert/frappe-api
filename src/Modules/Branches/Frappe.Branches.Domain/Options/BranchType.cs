using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>
/// How a branch is set up: a dining room, a stand, a kitchen for deliveries. It proposes, and the owner changes what it
/// proposed: it decides nothing but whether the branch has stops in place of an address and hours.
/// </summary>
internal sealed class BranchType : Option<BranchTypeCode>
{
    private readonly List<Service> _proposes = [];

    private BranchType(
        BranchTypeCode id,
        LocalizedText name,
        int position,
        LocalizedText description,
        bool showsAddress,
        bool hasStops
    )
        : base(id, name, position)
    {
        Description = description;
        ShowsAddress = showsAddress;
        HasStops = hasStops;
    }

    /// <summary>What makes somebody choose it.</summary>
    public LocalizedText Description { get; private set; }

    /// <summary>The ways of serving that a new branch of this type starts with.</summary>
    public IReadOnlyList<Service> Proposes => _proposes;

    /// <summary>Whether its address starts public.</summary>
    public bool ShowsAddress { get; private set; }

    /// <summary>Whether it goes from one place to another.</summary>
    public bool HasStops { get; private set; }

    public static BranchType List(BranchTypeCode code, ListedBranchType listed, int position)
    {
        var type = new BranchType(
            code,
            listed.Name,
            position,
            listed.Description,
            listed.ShowsAddress,
            listed.HasStops
        );
        type._proposes.AddRange(listed.Proposes);
        return type;
    }

    public void Become(ListedBranchType listed, int position)
    {
        Offer(listed.Name, position);
        Description = listed.Description;
        ShowsAddress = listed.ShowsAddress;
        HasStops = listed.HasStops;
        if (_proposes.SequenceEqual(listed.Proposes))
            return;

        _proposes.Clear();
        _proposes.AddRange(listed.Proposes);
    }
}
