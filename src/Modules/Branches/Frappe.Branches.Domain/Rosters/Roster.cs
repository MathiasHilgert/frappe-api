using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Rosters;

/// <summary>
/// How many branches a business may have. Its row is held while one is created or opened again, so two at the same time
/// take turns and never pass the maximum. It says nothing of whether the business works: that is asked each time.
/// </summary>
[AuditReadBy(Branches.BranchPermissions.View)]
internal sealed class Roster : AggregateRoot<RosterId>
{
    /// <summary>
    /// What every business has until whoever runs the platform raises it. One closed for good does not count.
    /// </summary>
    public const int Default = 50;

    /// <summary>The most it is raised to.</summary>
    public const int Highest = 500;

    private Roster(RosterId id, int? raisedTo)
        : base(id) => RaisedTo = raisedTo;

    /// <summary>None for whoever has the one of everybody.</summary>
    public int? RaisedTo { get; private set; }

    public void RaiseTo(RaisedMaximum maximum)
    {
        ArgumentNullException.ThrowIfNull(maximum);
        RaisedTo = maximum.Value == Default ? null : maximum.Value;
    }
}
