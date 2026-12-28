using Frappe.Media.Domain.Pictures.Events;
using Frappe.Platform.Domain;

namespace Frappe.Media.Domain.Pictures;

/// <summary>
/// A picture of a business: asked for by somebody who is about to upload it, and prepared once a module uses it. Its files
/// have its id for a name, so another picture is another address.
/// </summary>
[NotAudited("What a business does with a picture is audited where it is used, by the module that has it.")]
internal sealed class Picture : AggregateRoot<PictureId>
{
    /// <summary>How long one that nobody uses is kept.</summary>
    public static readonly TimeSpan UnusedFor = TimeSpan.FromDays(1);

    /// <summary>How long one that was taken away is still seen, where somebody kept its address.</summary>
    public static readonly TimeSpan SeenFor = TimeSpan.FromDays(30);

    /// <summary>How long it may take. From then on whoever uses it is told that it was not possible.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(20);

    private Picture(PictureId id)
        : base(id) { }

    public PictureState State { get; private set; }

    /// <summary>What it is used for; none until a module uses it.</summary>
    public PictureUse? UsedAs { get; private set; }

    /// <summary>
    /// The change of whoever uses it that was heard of last. Messages arrive in any order: a picture that was taken away is
    /// not used again because of an older one.
    /// </summary>
    public Revision Revision { get; private set; }

    /// <summary>Whether whoever uses it asked for a small PNG too, for a mail.</summary>
    public bool WantsInline { get; private set; }

    /// <summary>When it was used for the last time, and began to be prepared.</summary>
    public DateTimeOffset? AskedAt { get; private set; }

    public RefusalReason? RefusedBecause { get; private set; }

    /// <summary>Whether its smaller copies were made once. They are kept until the picture goes.</summary>
    public bool HasCopies { get; private set; }

    /// <summary>When its files may be deleted; none while it is used.</summary>
    public DateTimeOffset? GoesAt { get; private set; }

    /// <summary>How long it is kept once nobody uses it: where it was seen once, somebody may have its address.</summary>
    private TimeSpan Remaining => HasCopies ? SeenFor : UnusedFor;

    public static Picture Request(DateTimeOffset now) => new(PictureId.New()) { GoesAt = now + UnusedFor };

    /// <summary>
    /// A module uses it from now on. Says whether it has to be prepared: one that is too late, or that was refused, has not.
    /// </summary>
    public bool Use(PictureUse use, Revision revision, bool wantsInline, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(use);
        if (!revision.IsAfter(Revision))
            return false;

        Revision = revision;
        UsedAs = use;
        WantsInline = wantsInline;
        if (RefusedBecause is { } reason && IsFinal(reason))
        {
            Raise(new PictureRefused(Id, use, revision, reason));
            return false;
        }

        State = PictureState.Preparing;
        RefusedBecause = null;
        AskedAt = now;
        GoesAt = null;
        return true;
    }

    /// <summary>Whether that use may have it: it is of the first one that asked, until its files go.</summary>
    public bool IsFor(PictureUse use) => State is not PictureState.Going && (UsedAs is null || UsedAs == use);

    /// <summary>Whether it is still being prepared for that change.</summary>
    public bool IsPreparingFor(Revision revision) => State is PictureState.Preparing && Revision == revision;

    /// <summary>Its copies are made, and whoever uses it is told.</summary>
    /// <param name="inline">The small PNG, when it was asked for.</param>
    public void BeReady(string? inline)
    {
        State = PictureState.Ready;
        HasCopies = true;
        Raise(new PictureReady(Id, UsedAs!, Revision, inline));
    }

    public void Refuse(RefusalReason reason, DateTimeOffset now)
    {
        State = PictureState.Refused;
        RefusedBecause = reason;
        GoesAt = now + Remaining;
        Raise(new PictureRefused(Id, UsedAs!, Revision, reason));
    }

    /// <summary>Nobody uses it any more. It is not told: whoever took it away knows.</summary>
    public void Retire(PictureUse use, Revision revision, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(use);
        if (!revision.IsAfter(Revision))
            return;

        Revision = revision;
        UsedAs = use;
        if (State is PictureState.Refused)
            return;

        State = PictureState.Retired;
        GoesAt = now + Remaining;
    }

    /// <summary>Its files are deleted from now on. Asked again, whoever was interrupted goes on.</summary>
    public void Go() => State = PictureState.Going;

    /// <summary>Whether the file is to blame, and will be as long as it is that one.</summary>
    private static bool IsFinal(RefusalReason reason) => reason is not (RefusalReason.Missing or RefusalReason.Failed);
}
