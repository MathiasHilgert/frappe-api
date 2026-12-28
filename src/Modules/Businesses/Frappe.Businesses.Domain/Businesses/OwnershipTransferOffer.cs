namespace Frappe.Businesses.Domain.Businesses;

/// <summary>That one of the owners may become the primary one. It waits for them for seven days.</summary>
/// <param name="PersonId">Whom the business is offered to.</param>
/// <param name="ExpiresAt">Until when they may accept.</param>
internal sealed record OwnershipTransferOffer(PersonId PersonId, DateTimeOffset ExpiresAt)
{
    public static readonly TimeSpan Lasts = TimeSpan.FromDays(7);

    /// <summary>When it was offered. It says nothing of one that was cut short, which nobody accepts.</summary>
    public DateTimeOffset OfferedAt => ExpiresAt - Lasts;

    /// <summary>What a row says of it: two columns that are written together, or neither.</summary>
    public static OwnershipTransferOffer? Of(PersonId? person, DateTimeOffset? expiresAt) =>
        person is { } to && expiresAt is { } until ? new(to, until) : null;

    /// <summary>Whether they may still answer, whether or not the job that ends the old ones has passed.</summary>
    public bool WaitsAt(DateTimeOffset now) => now < ExpiresAt;
}
