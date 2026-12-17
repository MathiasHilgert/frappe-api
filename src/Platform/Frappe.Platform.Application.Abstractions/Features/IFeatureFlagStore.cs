using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Features;

/// <summary>Where the in-house provider reads flags from. The persistence capability implements it; modules never see it.</summary>
internal interface IFeatureFlagStore
{
    /// <summary>The names of the flags that are on for a tenant.</summary>
    ValueTask<IReadOnlyList<string>> ListEnabledAsync(TenantId tenant, CancellationToken cancellationToken);
}
