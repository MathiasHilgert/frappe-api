using Frappe.Identity.Contracts;

namespace Frappe.Identity.Application.People.ListPeople;

/// <summary>The ones there are, of a few that were asked for by name: there is no page to turn.</summary>
internal sealed record KnownPeople(IReadOnlyList<IdentityPerson> People);
