using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure.Persistence;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Tenancy;

/// <summary>
/// The language a business writes in is the one it is spoken to in. It is read before the work of the business starts,
/// so it comes from its card and not from its profile, which only that work reads. A message asks with its unit of work open:
/// it reads on the connection that it has, because waiting for another could be waiting for others that do the same.
/// </summary>
internal sealed class BusinessLocales(BusinessesDbContext context, ICache cache) : ITenantLocales
{
    /// <summary>Whoever changes it drops the copy, so this only bounds what a lost message may leave.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public async ValueTask<Locale?> DefaultOfAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        var language = await cache.GetOrCreateAsync(
            CacheKeys.InTenant(tenant, BusinessLanguage.Name),
            token => ReadAsync(tenant, token),
            Lifetime,
            cancellationToken
        );
        return language is null ? null : Locale.FromStorage(language);
    }

    private async ValueTask<string?> ReadAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        BusinessId business = new(tenant.Value);
        var language = await context
            .Cards.Where(card => card.BusinessId == business)
            .Select(card => card.Language)
            .SingleOrDefaultAsync(cancellationToken);
        return language?.Value;
    }
}
