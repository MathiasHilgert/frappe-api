namespace Frappe.Businesses.Domain.Businesses;

/// <summary>What changes in a business when support undoes what somebody did with the account of its primary owner.</summary>
/// <param name="PreviousOwnerId">Whoever was the primary owner until now; none when whoever has it keeps it.</param>
/// <param name="Out">Who came in meanwhile, and is out.</param>
internal sealed record TakeoverUndone(PersonId? PreviousOwnerId, IReadOnlyList<PersonId> Out);
