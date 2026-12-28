namespace Frappe.Businesses.Domain.Businesses;

/// <summary>That somebody else had the account of a person, and what they did with one business.</summary>
/// <param name="PersonId">Whose account.</param>
/// <param name="TakenAt">Since when somebody else had it.</param>
/// <param name="GivenBackAt">Until when.</param>
/// <param name="HandedOver">
/// Whether the business was offered from it to whoever became the primary owner, and never came back to that person since.
/// </param>
internal sealed record StolenAccount(
    PersonId PersonId,
    DateTimeOffset TakenAt,
    DateTimeOffset GivenBackAt,
    bool HandedOver
);
