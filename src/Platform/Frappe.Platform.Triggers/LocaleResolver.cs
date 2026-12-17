using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Triggers;

/// <summary>Decides the language of a run when its caller named none.</summary>
public sealed class LocaleResolver(ITenantLocales tenants, IOptions<LocalizationOptions> options)
{
    /// <summary>The platform's default locale.</summary>
    public Locale Default { get; } = Locale.Create(options.Value.Default).Value;

    /// <summary>The tenant's default locale, then the platform's.</summary>
    public async ValueTask<Locale> DefaultOfAsync(TenantId? tenant, CancellationToken cancellationToken) =>
        (tenant is { } known ? await tenants.DefaultOfAsync(known, cancellationToken) : null) ?? Default;
}
