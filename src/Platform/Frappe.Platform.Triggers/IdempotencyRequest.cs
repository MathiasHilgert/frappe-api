using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Triggers;

/// <summary>One use of an idempotency key. A key is scoped by tenant, principal and its own value.</summary>
/// <param name="Tenant">The tenant of the request.</param>
/// <param name="Principal">The caller; empty for an anonymous one.</param>
/// <param name="Key">The value the caller chose.</param>
/// <param name="RequestHash">A hash of the request, to tell a retry from a different request with the same key.</param>
/// <param name="Holder">
/// This one arrival of the request. A key is completed or released only by the arrival that holds it, never by
/// an earlier one whose lease expired.
/// </param>
public sealed record IdempotencyRequest(TenantId Tenant, string Principal, string Key, string RequestHash, Guid Holder);
