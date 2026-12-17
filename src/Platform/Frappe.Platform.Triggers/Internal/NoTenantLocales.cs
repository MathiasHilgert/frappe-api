using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>Stands in until a module owns tenants: no tenant has a default language.</summary>
internal sealed class NoTenantLocales : ITenantLocales
{
    public ValueTask<Locale?> DefaultOfAsync(TenantId tenant, CancellationToken cancellationToken) =>
        new((Locale?)null);
}
