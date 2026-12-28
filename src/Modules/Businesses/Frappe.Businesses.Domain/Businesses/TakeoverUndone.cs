namespace Frappe.Businesses.Domain.Businesses;

/// <summary>What changed in a business when support undid what somebody did with the account of its primary owner.</summary>
/// <param name="PreviousOwnerId">Whoever was the primary owner until now; none when it never passed to anybody else.</param>
/// <param name="Out">Who came in meanwhile, and is out.</param>
internal sealed record TakeoverUndone(PersonId? PreviousOwnerId, IReadOnlyList<PersonId> Out);
