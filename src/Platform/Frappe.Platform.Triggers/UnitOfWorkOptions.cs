using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Triggers;

/// <summary>How a unit of work opens its transaction.</summary>
/// <param name="Tenant">The tenant set for the transaction; <see langword="null"/> for work that belongs to no tenant.</param>
/// <param name="ReadOnly">Whether the transaction is read-only.</param>
public readonly record struct UnitOfWorkOptions(TenantId? Tenant, bool ReadOnly);
