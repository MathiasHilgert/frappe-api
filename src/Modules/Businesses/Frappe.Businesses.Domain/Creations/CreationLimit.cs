using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Creations;

/// <summary>
/// How many businesses somebody may be the primary owner of. Its row is held while they create one, so two at the same
/// time take turns. Its id is theirs.
/// </summary>
internal sealed class CreationLimit : AggregateRoot<PersonId>
{
    /// <summary>What everybody has until whoever runs the platform raises it.</summary>
    public const int Default = 10;

    private CreationLimit(PersonId id, int? raisedTo)
        : base(id) => RaisedTo = raisedTo;

    /// <summary>None for whoever has the one of everybody.</summary>
    public int? RaisedTo { get; private set; }

    /// <summary>Whoever has more than one brand asks support for it.</summary>
    public void RaiseTo(RaisedLimit limit)
    {
        ArgumentNullException.ThrowIfNull(limit);
        RaisedTo = limit.Value;
    }
}
