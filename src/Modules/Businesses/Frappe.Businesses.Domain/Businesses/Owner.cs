namespace Frappe.Businesses.Domain.Businesses;

/// <summary>Somebody who owns a business, and since when. They hold every permission in it.</summary>
internal sealed class Owner
{
    private Owner(PersonId personId, DateTimeOffset since, DateTimeOffset? invitedAt)
    {
        PersonId = personId;
        Since = since;
        InvitedAt = invitedAt;
    }

    public PersonId PersonId { get; private set; }

    public DateTimeOffset Since { get; private set; }

    /// <summary>
    /// When the invitation they came in by was sent; none for whoever came in by no invitation. It says who let them in, which
    /// the day they accepted does not: somebody may wait until the account it was sent from is of its owner again.
    /// </summary>
    public DateTimeOffset? InvitedAt { get; private set; }

    /// <summary>When somebody decided that they were to be an owner.</summary>
    public DateTimeOffset LetInAt => InvitedAt ?? Since;

    public static Owner Of(PersonId person, DateTimeOffset now, DateTimeOffset? invitedAt = null) =>
        new(person, now, invitedAt);
}
