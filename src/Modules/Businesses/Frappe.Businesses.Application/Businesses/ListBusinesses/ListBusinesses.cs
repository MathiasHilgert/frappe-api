using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.ListBusinesses;

/// <summary>The businesses of whoever is signed in, by name.</summary>
[Self]
internal sealed record ListBusinesses(PageRequest Page) : IQuery<Result<CursorPage<BusinessSummary>>>;
