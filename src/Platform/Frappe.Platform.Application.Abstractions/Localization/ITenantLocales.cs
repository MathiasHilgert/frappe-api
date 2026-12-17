using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>
/// The default language of each tenant. The module that owns tenants registers its own; until then no tenant has
/// one and the platform's default applies. It is asked on every request that names no language, so it caches.
/// </summary>
public interface ITenantLocales
{
    /// <summary>Returns the tenant's default locale, or <see langword="null"/> when it never chose one.</summary>
    ValueTask<Locale?> DefaultOfAsync(TenantId tenant, CancellationToken cancellationToken);
}
