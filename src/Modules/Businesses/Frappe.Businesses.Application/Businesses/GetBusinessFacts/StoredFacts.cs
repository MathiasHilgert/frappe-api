using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Businesses.GetBusinessFacts;

/// <summary>What happened to a business and what it says of itself, both of the same moment.</summary>
internal sealed record StoredFacts(BusinessLife Life, Profile Profile);
