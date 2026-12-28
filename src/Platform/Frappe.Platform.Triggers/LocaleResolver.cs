using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Triggers;

/// <summary>Decides the languages of a run when its caller named none.</summary>
public sealed class LocaleResolver(ITenantLocales tenants, IOptions<LocalizationOptions> options)
{
    /// <summary>The platform's default locale.</summary>
    public Locale Default { get; } = Locale.Create(options.Value.Default).Value;

    /// <summary>
    /// The language of the tenant, then the platform's. A tenant may write in one the system does not speak: its texts are
    /// read in it, and an error is written in the platform's.
    /// </summary>
    public async ValueTask<SettledLocales> DefaultsOfAsync(TenantId? tenant, CancellationToken cancellationToken)
    {
        var written = tenant is { } known ? await tenants.DefaultOfAsync(known, cancellationToken) : null;
        return DefaultsFor(written);
    }

    /// <summary>The languages of a run in a tenant that writes in that one, or in none.</summary>
    internal SettledLocales DefaultsFor(Locale? written) => new(SpokenFor(written) ?? Default, written ?? Default);

    /// <summary>The closest one the system speaks: whoever writes in the Spanish of Chile is spoken to in Spanish.</summary>
    private Locale? SpokenFor(Locale? written)
    {
        for (var candidate = written; candidate is not null; candidate = candidate.Parent)
        {
            if (candidate == Default || options.Value.Supported.Any(tag => Locale.Create(tag).Value == candidate))
                return candidate;
        }

        return null;
    }
}
