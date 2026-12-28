using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Types.ListBusinessTypes;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;

namespace Frappe.Businesses.Application.Types;

/// <summary>
/// The types on offer, in the language of whoever reads and in the order of the file. Only a deployment changes them, so
/// they are read from the cache.
/// </summary>
internal sealed class BusinessTypeCatalogue(IBusinessTypes types, ICache cache, CacheKeys keys, ICurrentLocale current)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public ValueTask<IReadOnlyList<BusinessTypeSummary>> OfferedAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            keys.Global("businesses.types", current.Reader.Value),
            ReadAsync,
            Lifetime,
            cancellationToken
        );

    private async ValueTask<IReadOnlyList<BusinessTypeSummary>> ReadAsync(CancellationToken cancellationToken)
    {
        var offered = await types.ListOfferedAsync(cancellationToken);
        return
        [
            .. offered.Select(type => new BusinessTypeSummary(
                type.Id.Value,
                type.Name.For(current.Reader, current.Locale),
                type.Description.For(current.Reader, current.Locale)
            )),
        ];
    }
}
