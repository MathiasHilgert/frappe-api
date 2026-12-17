using OpenFeature;

namespace Frappe.Platform.FeatureFlags.Internal;

/// <summary>
/// This host's OpenFeature client. OpenFeature keeps its providers in a static object, so each host registers its
/// own under a domain nobody else uses: two hosts in one process, as in tests, never read each other's flags.
/// </summary>
internal sealed class FlagClient(FeatureProvider provider)
{
    private readonly Lazy<Task<FeatureClient>> _client = new(async () =>
    {
        var domain = $"frappe-{Guid.NewGuid():N}";
        await Api.Instance.SetProviderAsync(domain, provider);
        return Api.Instance.GetClient(domain);
    });

    public Task<FeatureClient> GetAsync() => _client.Value;
}
