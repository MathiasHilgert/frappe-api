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
    private Erasure(ErasureId id, AuditKey actorKind, AuditKey actorKey, string signature, DateTimeOffset startedAt)
        : base(id)
    {
        ActorKind = actorKind;
        ActorKey = actorKey;
        Signature = signature;
        StartedAt = startedAt;
    }

    public AuditKey ActorKind { get; private set; }

    public AuditKey ActorKey { get; private set; }

    /// <summary>
    /// Of who and until when, with the key of the seals: whoever can only write in the database cannot say somebody was
    /// erased, nor that it was of what they did later. It is until it ended, and until it started while that is not known.
    /// </summary>
    public string Signature { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>How many entries were theirs; none known until it is done.</summary>
    public long? Entries { get; private set; }

    /// <summary>When nothing of them was left.</summary>
    public DateTimeOffset? ErasedAt { get; private set; }

    public static Erasure Start(ErasureId id, AuditKey kind, AuditKey key, string signature, DateTimeOffset now) =>
        new(id, kind, key, signature, now);

    /// <summary>Says that it is done. Said again, it changes nothing.</summary>
    /// <param name="entries">How many entries were theirs.</param>
    /// <param name="signature">The one that is of until now.</param>
    /// <param name="now">The moment.</param>
    public void Finish(long entries, string signature, DateTimeOffset now)
    {
        if (ErasedAt is not null)
            return;

        Entries = entries;
        Signature = signature;
        ErasedAt = now;
        Raise(new ActorErased(ActorKind, ActorKey, now));
    }
}
