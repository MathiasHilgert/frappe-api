using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.GetBusinessFacts;

/// <summary>Another module asks what the business of the work says of itself, and whether it works.</summary>
[System]
internal sealed record GetBusinessFacts : IQuery<Result<BusinessFacts>>;
