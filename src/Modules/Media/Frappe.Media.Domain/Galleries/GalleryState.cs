namespace Frappe.Media.Domain.Galleries;

/// <summary>
/// How a gallery was when somebody looked. Two that are the same say that nothing happened in between, which being open both
/// times does not: it may have been closed and opened again.
/// </summary>
/// <param name="IsClosed">Whether the business is closed.</param>
/// <param name="ClosedRevision">The last change of that. None is the first revision, as in a gallery nobody made yet.</param>
/// <param name="IsSuspended">Whether it is suspended.</param>
/// <param name="SuspendedRevision">The last change of that.</param>
/// <param name="Rounds">How many times its pictures were all shown or taken down.</param>
internal readonly record struct GalleryState(
    bool IsClosed,
    Revision ClosedRevision,
    bool IsSuspended,
    Revision SuspendedRevision,
    long Rounds
)
{
    public bool IsOpen => !IsClosed && !IsSuspended;
}
