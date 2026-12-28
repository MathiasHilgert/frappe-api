using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Erasures.EraseTenants;

/// <summary>Empties the audit of the tenants that were erased.</summary>
[System]
internal sealed record EraseTenants : ICommand<Result>;
