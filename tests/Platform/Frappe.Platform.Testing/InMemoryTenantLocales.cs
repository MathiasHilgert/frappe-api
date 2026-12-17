using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Testing;

/// <summary>The default languages the tests gave their tenants.</summary>
internal sealed class InMemoryTenantLocales : ITenantLocales
{
    private readonly ConcurrentDictionary<TenantId, Locale> _locales = new();

    public void Set(TenantId tenant, Locale locale) => _locales[tenant] = locale;

    public ValueTask<Locale?> DefaultOfAsync(TenantId tenant, CancellationToken cancellationToken) =>
        new(_locales.GetValueOrDefault(tenant));
}
