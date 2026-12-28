namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// That whoever reads an address may become an owner. It waits for them for seven days and takes the place of an owner
/// meanwhile.
/// </summary>
internal sealed class OwnerInvitation
{
    /// <summary>How long a link is good for, from when it is sent.</summary>
    public static readonly TimeSpan Lasts = TimeSpan.FromDays(7);

    /// <summary>How long one that is over is kept: the mail that says so names who it was for.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromDays(1);

    private OwnerInvitation(OwnerInvitationId id, PersonId invitedBy, int number, DateTimeOffset expiresAt)
    {
        Id = id;
        InvitedBy = invitedBy;
        Number = number;
        ExpiresAt = expiresAt;
    }

    public OwnerInvitationId Id { get; private set; }

    public InvitedEmail Email { get; private set; } = null!;

    public PersonId InvitedBy { get; private set; }

    /// <summary>How many times it was sent. A link says which one it is of, and only the last one is good.</summary>
    public int Number { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When the link that is good was sent. It says nothing of one that was cut short, which nobody accepts.</summary>
    public DateTimeOffset SentAt => ExpiresAt - Lasts;

    /// <summary>
    /// When whoever was invited said no, with an account or without one. From then on it is good for nothing, and the business
    /// ends it when it settles: that request was of nobody who is inside of it.
    /// </summary>
    public DateTimeOffset? RefusedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public static OwnerInvitation Of(InvitedEmail email, PersonId invitedBy, DateTimeOffset now) =>
        new(OwnerInvitationId.New(), invitedBy, number: 1, now + Lasts) { Email = email };

    /// <summary>Whether somebody may still answer it, whether or not the job that ends the old ones has passed.</summary>
    public bool WaitsAt(DateTimeOffset now) => EndedAt is null && RefusedAt is null && now < ExpiresAt;

    /// <summary>Whether the link with that number may still be used.</summary>
    public bool IsGoodFor(int number, DateTimeOffset now) => number == Number && WaitsAt(now);

    internal void SendAgain(DateTimeOffset now)
    {
        Number++;
        ExpiresAt = now + Lasts;
    }

    internal void CutShort(DateTimeOffset now) => ExpiresAt = now;

    internal void Refuse(DateTimeOffset now) => RefusedAt = now;

    internal void End(DateTimeOffset now) => EndedAt = now;
}
