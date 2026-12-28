namespace Frappe.Businesses.Domain.Businesses;

/// <summary>What happened to a business, and when. What it is now follows from it, and is not kept apart.</summary>
/// <param name="ClosedAt">When its primary owner closed it.</param>
/// <param name="ClosesOn">When it is closed for good, unless it is opened again before.</param>
/// <param name="SuspendedAt">When whoever runs the platform stopped it.</param>
/// <param name="ArchivedAt">When its days to be opened again ended.</param>
/// <param name="ErasedAt">When what was kept of it was deleted.</param>
internal sealed record BusinessLife(
    DateTimeOffset? ClosedAt,
    DateTimeOffset? ClosesOn,
    DateTimeOffset? SuspendedAt,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? ErasedAt
)
{
    /// <summary>
    /// A business may be closed while it is suspended, and it goes on being suspended: only whoever stopped it lifts that.
    /// </summary>
    public BusinessState State =>
        this switch
        {
            { ErasedAt: not null } => BusinessState.Erased,
            { ArchivedAt: not null } => BusinessState.Archived,
            { SuspendedAt: not null } => BusinessState.Suspended,
            { ClosedAt: not null } => BusinessState.Closing,
            _ => BusinessState.Open,
        };
}
