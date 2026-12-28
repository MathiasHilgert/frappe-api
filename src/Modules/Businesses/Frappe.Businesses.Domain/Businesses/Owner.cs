namespace Frappe.Businesses.Domain.Businesses;

/// <summary>Somebody who owns a business, and since when. They hold every permission in it.</summary>
internal sealed class Owner
{
    private Owner(PersonId personId, DateTimeOffset since)
    {
        PersonId = personId;
        Since = since;
    }

    public PersonId PersonId { get; private set; }

    public DateTimeOffset Since { get; private set; }

    public static Owner Of(PersonId person, DateTimeOffset now) => new(person, now);
}
