using Frappe.Audit.Domain.Erasures.Events;
using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Erasures;

/// <summary>
/// That the audit is emptied of what is personal of somebody. It is written down before it is done, and finished once it is:
/// whoever finds a name missing can always tell one that was erased from one that somebody took. What they did stays with
/// their id, and so does this.
/// </summary>
internal sealed class Erasure : AggregateRoot<ErasureId>
{
    private Erasure(ErasureId id, AuditKey actorKind, AuditKey actorKey, DateTimeOffset startedAt)
        : base(id)
    {
        ActorKind = actorKind;
        ActorKey = actorKey;
        StartedAt = startedAt;
    }

    public AuditKey ActorKind { get; private set; }

    public AuditKey ActorKey { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>How many entries were theirs; none known until it is done.</summary>
    public long? Entries { get; private set; }

    /// <summary>When nothing of them was left.</summary>
    public DateTimeOffset? ErasedAt { get; private set; }

    public static Erasure Start(AuditKey kind, AuditKey key, DateTimeOffset now) =>
        new(ErasureId.New(), kind, key, now);

    /// <summary>Says that it is done. Said again, it changes nothing.</summary>
    public void Finish(long entries, DateTimeOffset now)
    {
        if (ErasedAt is not null)
            return;

        Entries = entries;
        ErasedAt = now;
        Raise(new ActorErased(ActorKind, ActorKey, now));
    }
}
