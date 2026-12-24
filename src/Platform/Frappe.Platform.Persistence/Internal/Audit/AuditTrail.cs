namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What the unit of work of this scope has touched so far, until it is written with it.</summary>
internal sealed class AuditTrail
{
    private readonly List<AuditTarget> _targets = [];

    public void Add(IEnumerable<AuditTarget> targets) => _targets.AddRange(targets);

    /// <summary>
    /// Gives what was touched and forgets it. A handler with an external effect opens several units of work in one scope,
    /// and one that was undone touched nothing.
    /// </summary>
    public IReadOnlyList<AuditTarget> Take()
    {
        AuditTarget[] taken = [.. _targets];
        _targets.Clear();
        return taken;
    }
}
