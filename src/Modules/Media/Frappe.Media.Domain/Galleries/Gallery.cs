using Frappe.Media.Domain.Pictures;
using Frappe.Media.Domain.Pictures.Events;
using Frappe.Platform.Domain;

namespace Frappe.Media.Domain.Galleries;

/// <summary>
/// The pictures of a business, all together: they are seen while it is open. Being closed and being suspended are two
/// things, so each one keeps the last change that was heard of it.
/// </summary>
[NotAudited("It follows the business, and that is audited there.")]
internal sealed class Gallery(GalleryId id) : AggregateRoot<GalleryId>(id)
{
    public bool IsClosed { get; private set; }

    /// <summary>The version of the business that said so.</summary>
    public Revision ClosedRevision { get; private set; }

    public bool IsSuspended { get; private set; }

    public Revision SuspendedRevision { get; private set; }

    /// <summary>
    /// How many times somebody set out to put what is seen as the business is. Whoever shows one picture compares it: when it
    /// moved, that one may have been taken down, and nobody listed it to be put again.
    /// </summary>
    public long Rounds { get; private set; }

    public GalleryState State => new(IsClosed, ClosedRevision, IsSuspended, SuspendedRevision, Rounds);

    public bool IsOpen => State.IsOpen;

    /// <summary>
    /// The business changed. Messages arrive in any order: one that is older than the last is nothing new.
    /// </summary>
    /// <returns>Whether what is seen changed.</returns>
    public bool Follow(BusinessChange change, Revision revision)
    {
        var wasOpen = IsOpen;
        if (change is BusinessChange.Closed or BusinessChange.Reopened)
        {
            if (revision.IsAfter(ClosedRevision))
                (IsClosed, ClosedRevision) = (change is BusinessChange.Closed, revision);
        }
        else if (revision.IsAfter(SuspendedRevision))
        {
            (IsSuspended, SuspendedRevision) = (change is BusinessChange.Suspended, revision);
        }

        return IsOpen != wasOpen;
    }

    /// <summary>Somebody is about to show every picture, or to take them down. It is said before the first one.</summary>
    /// <returns>How the gallery is, which says which of the two.</returns>
    public GalleryState BeginRound()
    {
        Rounds++;
        return State;
    }

    /// <summary>Tells whoever uses a picture that there is none like that here.</summary>
    public void Miss(PictureId picture, PictureUse use, Revision revision) =>
        Raise(new PictureRefused(picture, use, revision, RefusalReason.Missing));
}
