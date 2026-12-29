using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.ListOwnerIds;

/// <summary>Another module asks who has to hear of something that happened in the business of the work.</summary>
[System]
internal sealed record ListOwnerIds : IQuery<Result<OwnerIds>>;
