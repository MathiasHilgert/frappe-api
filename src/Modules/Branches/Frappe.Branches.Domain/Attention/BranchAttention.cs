using Frappe.Branches.Domain.Attention.Events;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Attention;

/// <summary>
/// What was told that a branch needs, and when, so that nobody is told the same every hour. It is apart from the branch: telling
/// something of it is no change of it.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class BranchAttention : AggregateRoot<BranchId>
{
    private BranchAttention(BranchId id)
        : base(id) { }

    public DateTimeOffset? NoContactAt { get; private set; }

    public DateTimeOffset? NoStopsAheadAt { get; private set; }

    public DateTimeOffset? ClosedWithoutEndAt { get; private set; }

    public DateTimeOffset? LongInPreparationAt { get; private set; }

    public static BranchAttention Of(BranchId branch) => new(branch);

    /// <summary>
    /// Tells what is new. What was put right is forgotten, so it is told again if it happens again, but a long preparation: that
    /// one is told once in the life of a branch.
    /// </summary>
    public void Look(IReadOnlyCollection<AttentionReason> needs, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(needs);
        NoContactAt = Follow(AttentionReason.NoContact, NoContactAt);
        NoStopsAheadAt = Follow(AttentionReason.NoStopsAhead, NoStopsAheadAt);
        ClosedWithoutEndAt = Follow(
            AttentionReason.ClosedWithoutEnd,
            ClosedWithoutEndAt <= now.AddDays(-AttentionReasons.LongWhile) ? null : ClosedWithoutEndAt
        );
        if (LongInPreparationAt is null)
            LongInPreparationAt = Follow(AttentionReason.LongInPreparation, toldAt: null);

        DateTimeOffset? Follow(AttentionReason what, DateTimeOffset? toldAt)
        {
            if (!needs.Contains(what))
                return null;

            if (toldAt is null)
                Raise(new AttentionNeeded(Id, what, now));

            return toldAt ?? now;
        }
    }
}
